using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using AutoInstall.Core;
using AutoInstall.Web.Snapshot;
using Microsoft.AspNetCore.Http.Json;
using Schneegans.Unattend;

namespace AutoInstall.Web;

/// <summary>
/// Hosts the local ASP.NET Core application that serves the UI and generation API.
/// </summary>
public sealed class ServerHost
{
  private readonly WebApplication app;
  private readonly Binder binder = new();
  private readonly UnattendGenerator generator;
  private readonly SaveProgressState saveProgress = new();

  public ServerHost(string[] args)
  {
    generator = binder.Generator;

    var builder = WebApplication.CreateBuilder(args);
    int port = FindFreePort(ParsePort(Environment.GetEnvironmentVariable("AUTOINSTALL_PORT")));
    builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
    builder.Services.Configure<JsonOptions>(options =>
    {
      options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });

    app = builder.Build();

    app.MapGet("/", () => Asset("index.html", "text/html; charset=utf-8"));
    app.MapGet("/index.html", () => Asset("index.html", "text/html; charset=utf-8"));
    app.MapGet("/app.js", () => Asset("app.js", "text/javascript; charset=utf-8"));
    app.MapGet("/style.css", () => Asset("style.css", "text/css; charset=utf-8"));
    app.MapGet("/i18n.js", () => Asset("i18n.js", "text/javascript; charset=utf-8"));
    app.MapGet("/snapshot.js", () => Asset("snapshot.js", "text/javascript; charset=utf-8"));
    app.MapGet("/logo.png", () => BinaryAsset("logo.png", "image/png"));

    app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
    app.MapGet("/api/defaults", () => Results.Text(SiteDefaults.Json, "application/json; charset=utf-8"));
    app.MapGet("/api/meta", BuildMeta);
    app.MapGet("/api/scan/apps", () => Results.Ok(AppScanner.Scan()));
    app.MapGet("/api/scan/drivers", () => Results.Ok(DriverScanner.Scan()));
    app.MapPost("/api/scan/apps/parse", async (HttpRequest request) =>
    {
      using var reader = new StreamReader(request.Body, Encoding.UTF8);
      string json = await reader.ReadToEndAsync();
      try
      {
        IReadOnlyList<WingetPackage> packages = WingetClient.Parse(json);
        return Results.Ok(AppScanner.Scan(packages));
      }
      catch (Exception exception)
      {
        return Results.Ok(new AppScanResult(true, null, exception.Message, [], 0));
      }
    });
    app.MapGet("/api/winget/status", () => Results.Ok(WingetClient.GetStatus()));

    app.MapGet("/api/scan/settings", () => Results.Ok(SettingsScanner.Scan()));

    app.MapPost("/api/scan/data", (DataScanRequest request) =>
      Results.Ok(DataScanner.Scan(
        (request.Apps ?? [])
          .Select(app => (app.Id ?? string.Empty, app.Name ?? string.Empty))
          .ToArray())));

    app.MapPost("/api/package/save", (PackageSaveRequest request) =>
    {
      saveProgress.Start();
      try
      {
        var data = (request.Data ?? [])
          .Where(item => !string.IsNullOrWhiteSpace(item.Path))
          .Select(item => (
            item.AppId ?? string.Empty,
            item.AppName ?? Path.GetFileName(item.Path) ?? string.Empty,
            item.Path!,
            item.Kind ?? "local"))
          .ToList();

        string path = SnapshotStore.Save(
          request.Folder ?? string.Empty,
          request.Name ?? string.Empty,
          request.Apps ?? [],
          request.Drivers ?? [],
          data,
          (request.Settings ?? []).Count == 0 ? null : SettingsScanner.Scan(request.Settings).Items,
          saveProgress);
        var export = DriverExporter.Export(
          (request.Drivers ?? []).Select(driver => driver.Inf).ToArray(),
          Path.Combine(path, "drivers"));
        saveProgress.Exported(export.Exported);
        return Results.Ok(new
        {
          ok = true,
          path,
          exported = export.Exported,
          warning = export.Ok ? null : export.Error
        });
      }
      catch (PackageException exception)
      {
        return Results.BadRequest(new { error = exception.Message });
      }
      catch (Exception exception)
      {
        return Results.Problem(exception.Message);
      }
      finally
      {
        saveProgress.Finish();
      }
    });

    app.MapGet("/api/package/progress", () => Results.Ok(saveProgress.Snapshot()));

    app.MapPost("/api/package/reveal", (PackagePathRequest request) =>
    {
      string path = request.Path ?? string.Empty;
      if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
      {
        return Results.BadRequest(new { error = "Папка снимка не найдена." });
      }

      Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
      return Results.Ok(new { ok = true });
    });

    app.MapPost("/api/package/open", (PackagePathRequest request) =>
    {
      try
      {
        return Results.Ok(SnapshotStore.Load(request.Path ?? string.Empty));
      }
      catch (PackageException exception)
      {
        return Results.BadRequest(new { error = exception.Message });
      }
    });

    app.MapPost("/api/package/check", (PackagePathRequest request) =>
      Results.Ok(PackageChecker.Check(request.Path ?? string.Empty)));

    app.MapPost("/api/package/bundle", (BundleRequest request) =>
    {
      try
      {
        string path = BundleBuilder.Build(
          request.Path ?? string.Empty,
          request.Folder ?? string.Empty,
          request.Name ?? "snapshot");
        return Results.Ok(new { ok = true, path });
      }
      catch (PackageException exception)
      {
        return Results.BadRequest(new { error = exception.Message });
      }
      catch (Exception exception)
      {
        return Results.Problem(exception.Message);
      }
    });

    app.MapPost("/api/package/list", (PackageListRequest request) =>
      Results.Ok(new { ok = true, packages = SnapshotStore.List(request.Folders ?? []) }));

    app.MapPost("/api/package/delete", (PackagePathRequest request) =>
    {
      try
      {
        SnapshotStore.Delete(request.Path ?? string.Empty);
        return Results.Ok(new { ok = true });
      }
      catch (PackageException exception)
      {
        return Results.BadRequest(new { error = exception.Message });
      }
      catch (Exception exception)
      {
        return Results.Problem(exception.Message);
      }
    });

    app.MapPost("/api/generate", (GenerateRequest request) =>
    {
      try
      {
        (byte[] bytes, string fileName) = BuildXml(request);
        return Results.File(bytes, "application/xml", fileName);
      }
      catch (Exception exception)
      {
        return ErrorResult(exception);
      }
    });

    app.MapPost("/api/preview", (GenerateRequest request) =>
    {
      try
      {
        (byte[] bytes, _) = BuildXml(request);
        return Results.Text(Encoding.ASCII.GetString(bytes), "text/plain; charset=utf-8");
      }
      catch (Exception exception)
      {
        return ErrorResult(exception);
      }
    });
  }

  public string Address { get; private set; } = string.Empty;

  public void Start()
  {
    app.Start();
    Address = app.Urls.First();
  }

  public void Stop()
  {
    try
    {
      app.StopAsync().GetAwaiter().GetResult();
      app.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
    catch
    {
      // The process is shutting down anyway.
    }
  }

  private IResult BuildMeta()
  {
    object editions = generator.WindowsEditions.Values
      .Where(e => e.Visible)
      .Select(e => new { id = e.Id, name = e.DisplayName, key = e.ProductKey });

    // Списки языков, регионов и раскладок приходят из библиотеки в порядке
    // идентификаторов; в интерфейсе они показываются по алфавиту.
    object languages = generator.ImageLanguages.Values
      .Select(e => new { id = e.Id, name = e.DisplayName })
      .OrderBy(e => e.name, StringComparer.InvariantCultureIgnoreCase);

    object keyboards = generator.KeyboardIdentifiers.Values
      .Select(e => new { id = e.Id, name = e.DisplayName })
      .OrderBy(e => e.name, StringComparer.InvariantCultureIgnoreCase);

    object locales = generator.UserLocales.Values
      .Select(e => new { id = e.Id, name = e.DisplayName, lcid = e.LCID, keyboard = e.KeyboardLayout?.Id, geoid = e.GeoLocation?.Id })
      .OrderBy(e => e.name, StringComparer.InvariantCultureIgnoreCase);

    object geos = generator.GeoLocations.Values
      .Select(e => new { id = e.Id, name = e.DisplayName })
      .OrderBy(e => e.name, StringComparer.InvariantCultureIgnoreCase);

    object zones = generator.TimeOffsets.Values
      .Select(e => new { id = e.Id, name = e.DisplayName });

    object icons = generator.DesktopIcons.Values
      .Select(e => new { id = e.Id, name = e.DisplayName });

    object folders = generator.StartFolders.Values
      .Select(e => new { id = e.Id, name = e.DisplayName });

    object bloatwares = generator.Bloatwares.Values
      .Select(e => new { id = e.Id, name = e.DisplayName })
      .OrderBy(e => e.name);

    return Results.Ok(new { editions, languages, keyboards, locales, geos, zones, icons, folders, bloatwares });
  }

  public (byte[] Bytes, string FileName) BuildXml(GenerateRequest request)
  {
    Configuration config = binder.Bind(request.Values);
    if (!string.IsNullOrWhiteSpace(request.Package) && Directory.Exists(request.Package))
    {
      var scripts = config.ScriptSettings.Scripts
        .Append(new Script(ProvisioningBootstrap.Script, ScriptPhase.System, ScriptType.Cmd))
        .Append(new Script(ProvisioningBootstrap.FirstLogonScript, ScriptPhase.FirstLogon, ScriptType.Cmd));
      config = config with
      {
        ScriptSettings = new ScriptSettings(scripts, config.ScriptSettings.RestartExplorer)
      };
    }
    var document = generator.GenerateXml(config);
    if (!string.IsNullOrWhiteSpace(request.Url) && !request.Url.Contains("--"))
    {
      document.DocumentElement!.PrependChild(document.CreateComment(request.Url));
    }
    byte[] bytes = UnattendGenerator.Serialize(document);
    return (bytes, "autounattend.xml");
  }

  private static IResult ErrorResult(Exception exception)
  {
    return exception is ConfigurationException
      ? Results.BadRequest(new { error = exception.Message })
      : Results.Problem(exception.Message);
  }

  private static IResult Asset(string name, string contentType)
  {
    var assembly = typeof(ServerHost).Assembly;
    using Stream? stream = assembly.GetManifestResourceStream($"AutoInstall.Web.wwwroot.{name}");
    if (stream is null)
    {
      return Results.NotFound();
    }
    using var reader = new StreamReader(stream, Encoding.UTF8);
    return Results.Content(reader.ReadToEnd(), contentType);
  }

  /// <summary>
  /// Serves a binary asset (images) without text decoding.
  /// </summary>
  private static IResult BinaryAsset(string name, string contentType)
  {
    var assembly = typeof(ServerHost).Assembly;
    using Stream? stream = assembly.GetManifestResourceStream($"AutoInstall.Web.wwwroot.{name}");
    if (stream is null)
    {
      return Results.NotFound();
    }
    using var buffer = new MemoryStream();
    stream.CopyTo(buffer);
    return Results.File(buffer.ToArray(), contentType);
  }

  private static int ParsePort(string? value)
  {
    return int.TryParse(value, out int port) && port > 0 && port <= 65535 ? port : 5188;
  }

  private static int FindFreePort(int preferred)
  {
    for (int candidate = preferred; candidate < preferred + 20; candidate++)
    {
      try
      {
        using var listener = new TcpListener(IPAddress.Loopback, candidate);
        listener.Start();
        return candidate;
      }
      catch (SocketException)
      {
        // Try the next port.
      }
    }
    using var any = new TcpListener(IPAddress.Loopback, 0);
    any.Start();
    return ((IPEndPoint)any.LocalEndpoint).Port;
  }
}

public sealed class GenerateRequest
{
  public Dictionary<string, JsonElement> Values { get; set; } = new();
  public string? Url { get; set; }
  public string? Package { get; set; }
}

public sealed class PackageSaveRequest
{
  public string? Folder { get; set; }
  public string? Name { get; set; }
  public List<PackageApp>? Apps { get; set; }
  public List<PackageDriver>? Drivers { get; set; }
  public List<DataSelection>? Data { get; set; }
  public List<string>? Settings { get; set; }
}

public sealed class DataSelection
{
  public string? AppId { get; set; }
  public string? AppName { get; set; }
  public string? Path { get; set; }
  public string? Kind { get; set; }
}

public sealed class DataScanRequest
{
  public List<AppRef>? Apps { get; set; }
}

public sealed class AppRef
{
  public string? Id { get; set; }
  public string? Name { get; set; }
}

public sealed class PackagePathRequest
{
  public string? Path { get; set; }
}

public sealed class PackageListRequest
{
  public List<string>? Folders { get; set; }
}

public sealed class BundleRequest
{
  public string? Path { get; set; }
  public string? Folder { get; set; }
  public string? Name { get; set; }
}

/// <summary>Ход сохранения снимка: интерфейс опрашивает его, пока идёт запись.</summary>
public sealed class SaveProgressState : IProgress<SaveProgress>
{
  private readonly object gate = new();
  private bool running;
  private string stage = "data";
  private int percent;

  public void Start()
  {
    lock (gate)
    {
      running = true;
      stage = "data";
      percent = 0;
    }
  }

  public void Finish()
  {
    lock (gate)
    {
      running = false;
      stage = "done";
      percent = 100;
    }
  }

  public void Report(SaveProgress value)
  {
    int share = value.Total <= 0 ? 0 : (int)Math.Clamp(value.Done * 90L / value.Total, 0, 90);
    lock (gate)
    {
      stage = value.Stage;
      percent = Math.Max(percent, share);
    }
  }

  public void Exported(int exported)
  {
    lock (gate)
    {
      stage = "drivers";
      percent = Math.Max(percent, exported > 0 ? 95 : 90);
    }
  }

  public object Snapshot()
  {
    lock (gate)
    {
      return new { running, stage, percent };
    }
  }
}
