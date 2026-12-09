using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AutoInstall.Web.Snapshot;

/// <summary>Программа в пакете снимка.</summary>
public sealed record PackageApp(string Id, string Name, string Version);

/// <summary>Драйвер в пакете снимка.</summary>
public sealed record PackageDriver(string Inf, string Name, string Provider, string Version, string Class);

/// <summary>Скопированная папка данных программы.</summary>
public sealed record PackageDataItem(string AppId, string AppName, string Folder, string Kind, long SizeBytes);

/// <summary>Содержимое <c>manifest.json</c> пакета.</summary>
public sealed record PackageManifest(
  int Format,
  string Name,
  string CreatedAt,
  string Machine,
  string Windows,
  IReadOnlyList<PackageApp> Apps,
  IReadOnlyList<PackageDriver> Drivers,
  IReadOnlyList<PackageDataItem>? Data = null,
  IReadOnlyList<PackageSetting>? Settings = null,
  PackageWallpaper? Wallpaper = null,
  PackageExtras? Extras = null)
{
  public const int CurrentFormat = 1;

  public static PackageManifest Create(
    string name,
    IReadOnlyList<PackageApp> apps,
    IReadOnlyList<PackageDriver> drivers,
    IReadOnlyList<PackageDataItem>? data = null,
    IReadOnlyList<PackageSetting>? settings = null,
    PackageWallpaper? wallpaper = null,
    PackageExtras? extras = null) =>
    new(
      CurrentFormat,
      name,
      DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
      Environment.MachineName,
      DescribeWindows(),
      apps,
      drivers,
      data,
      settings,
      wallpaper,
      extras);

  private static string DescribeWindows()
  {
    return RuntimeInformation.OSDescription
      .Replace("Microsoft Windows ", string.Empty, StringComparison.OrdinalIgnoreCase)
      .Trim();
  }
}

/// <summary>Пакет, найденный на диске: для списка снимков.</summary>
public sealed record PackageEntry(
  string Path,
  string Name,
  string CreatedAt,
  string Machine,
  string Windows,
  int Apps,
  int Drivers,
  int Data,
  int Settings,
  long SizeBytes,
  bool Ok,
  string? Error);

/// <summary>Ошибка при сохранении или чтении пакета.</summary>
public sealed class PackageException(string message) : Exception(message);

/// <summary>Ход сохранения пакета: этап, сделано и всего байт.</summary>
public sealed record SaveProgress(string Stage, long Done, long Total);

/// <summary>Сохранение и чтение пакета снимка (папка <c>*.awpkg</c>).</summary>
public static class SnapshotStore
{
  public const string Extension = ".awpkg";
  public const string ManifestFile = "manifest.json";

  private static readonly JsonSerializerOptions Json = new()
  {
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
  };

  public static string Save(
    string folder,
    string name,
    IReadOnlyList<PackageApp> apps,
    IReadOnlyList<PackageDriver> drivers,
    IReadOnlyList<(string AppId, string AppName, string Path, string Kind)>? data = null,
    IReadOnlyList<PackageSetting>? settings = null,
    IProgress<SaveProgress>? progress = null)
  {
    if (string.IsNullOrWhiteSpace(folder))
    {
      throw new PackageException("Не выбрана папка для пакета.");
    }

    if (!Directory.Exists(folder))
    {
      throw new PackageException($"Папка «{folder}» не существует.");
    }

    string packageName = SanitizeName(name);
    string path = Path.Combine(folder, packageName + Extension);

    // Пакет собирается рядом и подменяет старый целиком: иначе после повторного
    // сохранения под тем же именем в пакете остаются папки прошлого выбора.
    string staging = path + ".new-" + Guid.NewGuid().ToString("N")[..8];
    long done = 0;
    long total = (data ?? []).Sum(item => MeasureFolder(item.Path)) + ExtrasCapture.Measure();

    void Report(string stage)
    {
      progress?.Report(new SaveProgress(stage, done, total));
    }

    Report("data");
    Directory.CreateDirectory(staging);
    try
    {
      IReadOnlyList<PackageDataItem>? copied = data is null || data.Count == 0
        ? null
        : DataScanner.Copy(staging, data, bytes =>
        {
          done += bytes;
          Report("data");
        });

      PackageWallpaper? wallpaper = WallpaperStore.Capture(staging);
      Report("extras");
      PackageExtras extras = ExtrasCapture.Capture(staging, bytes =>
      {
        done += bytes;
        Report("extras");
      });
      PackageManifest manifest = PackageManifest.Create(packageName, apps, drivers, copied, settings, wallpaper, extras);
      Report("write");

      if (settings is { Count: > 0 })
      {
        Directory.CreateDirectory(Path.Combine(staging, "settings"));
        File.WriteAllText(
          Path.Combine(staging, "settings", "settings.json"),
          JsonSerializer.Serialize(settings, Json),
          new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
      }
      File.WriteAllText(
        Path.Combine(staging, ManifestFile),
        JsonSerializer.Serialize(manifest, Json),
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

      Directory.CreateDirectory(Path.Combine(staging, "apps"));
      File.WriteAllText(
        Path.Combine(staging, "apps", "winget.json"),
        WingetImportFile(apps),
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
    catch
    {
      TryDeleteDirectory(staging);
      throw;
    }

    string? previous = null;
    if (Directory.Exists(path))
    {
      previous = path + ".old-" + Guid.NewGuid().ToString("N")[..8];
      Directory.Move(path, previous);
    }
    try
    {
      Directory.Move(staging, path);
    }
    catch
    {
      if (previous is not null)
      {
        Directory.Move(previous, path);
      }
      TryDeleteDirectory(staging);
      throw;
    }
    if (previous is not null)
    {
      TryDeleteDirectory(previous);
    }

    return path;
  }

  /// <summary>
  /// Находит пакеты, лежащие прямо в указанных папках. Глубокий поиск не
  /// делается: список показывает то, что приложение сохраняло или открывало.
  /// </summary>
  public static IReadOnlyList<PackageEntry> List(IEnumerable<string> folders)
  {
    var entries = new List<PackageEntry>();
    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (string folder in folders)
    {
      if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
      {
        continue;
      }

      string full = Path.GetFullPath(folder);
      if (!seen.Add(full))
      {
        continue;
      }

      IEnumerable<string> candidates;
      try
      {
        candidates = Directory.EnumerateDirectories(full, "*" + Extension).ToList();
      }
      catch (IOException)
      {
        continue;
      }
      catch (UnauthorizedAccessException)
      {
        continue;
      }

      foreach (string path in candidates)
      {
        entries.Add(Describe(path));
      }
    }

    return entries
      .OrderByDescending(entry => entry.CreatedAt, StringComparer.Ordinal)
      .ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
      .ToList();
  }

  private static PackageEntry Describe(string path)
  {
    string name = Path.GetFileName(path);
    long size = MeasureFolder(path);

    if (!File.Exists(Path.Combine(path, ManifestFile)))
    {
      return new PackageEntry(path, name, string.Empty, string.Empty, string.Empty,
        0, 0, 0, 0, size, false, $"нет файла {ManifestFile}");
    }

    try
    {
      PackageManifest manifest = Load(path);
      return new PackageEntry(
        path,
        manifest.Name,
        manifest.CreatedAt,
        manifest.Machine,
        manifest.Windows,
        manifest.Apps.Count,
        manifest.Drivers.Count,
        manifest.Data?.Count ?? 0,
        manifest.Settings?.Count ?? 0,
        size,
        true,
        null);
    }
    catch (PackageException exception)
    {
      return new PackageEntry(path, name, string.Empty, string.Empty, string.Empty,
        0, 0, 0, 0, size, false, exception.Message);
    }
  }

  private static long MeasureFolder(string path)
  {
    long total = 0;
    try
    {
      foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
      {
        try
        {
          total += new FileInfo(file).Length;
        }
        catch (IOException)
        {
        }
      }
    }
    catch (IOException)
    {
    }
    catch (UnauthorizedAccessException)
    {
    }
    return total;
  }

  /// <summary>
  /// Удаляет папку пакета. Удаляется только папка с <c>manifest.json</c> и
  /// расширением <c>.awpkg</c>, чтобы случайный путь не унёс чужие файлы.
  /// </summary>
  public static void Delete(string path)
  {
    if (string.IsNullOrWhiteSpace(path))
    {
      throw new PackageException("Не выбран пакет для удаления.");
    }

    string full = Path.GetFullPath(path);
    if (!Directory.Exists(full))
    {
      throw new PackageException($"Папка «{path}» не найдена.");
    }
    if (!full.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
    {
      throw new PackageException($"Удалить можно только папку пакета ({Extension}).");
    }
    if (!File.Exists(Path.Combine(full, ManifestFile)))
    {
      throw new PackageException($"В папке «{path}» нет файла {ManifestFile}.");
    }

    Directory.Delete(full, recursive: true);
  }

  private static void TryDeleteDirectory(string path)
  {
    try
    {
      if (Directory.Exists(path))
      {
        Directory.Delete(path, recursive: true);
      }
    }
    catch (IOException)
    {
    }
    catch (UnauthorizedAccessException)
    {
    }
  }

  public static PackageManifest Load(string path)
  {
    string manifestPath = Path.Combine(path, ManifestFile);
    if (!File.Exists(manifestPath))
    {
      throw new PackageException($"В папке «{path}» нет файла {ManifestFile}.");
    }

    PackageManifest? manifest;
    try
    {
      manifest = JsonSerializer.Deserialize<PackageManifest>(File.ReadAllText(manifestPath), Json);
    }
    catch (JsonException exception)
    {
      throw new PackageException($"Не удалось прочитать {ManifestFile}: {exception.Message}");
    }

    if (manifest is null)
    {
      throw new PackageException($"Файл {ManifestFile} пуст.");
    }

    if (manifest.Format > PackageManifest.CurrentFormat)
    {
      throw new PackageException(
        $"Пакет создан более новой версией Autowinstapp (формат {manifest.Format}). Обновите приложение.");
    }

    return manifest;
  }

  /// <summary>Файл, который принимает <c>winget import</c>.</summary>
  public static string WingetImportFile(IReadOnlyList<PackageApp> apps)
  {
    var document = new WingetFile(
      "https://aka.ms/winget-packages.schema.2.0.json",
      DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
      [
        new WingetSource(
          apps.Select(app => new WingetPackageEntry(app.Id, app.Version)).ToList(),
          new WingetSourceDetails(
            "https://cdn.winget.microsoft.com/cache",
            "Microsoft.Winget.Source_8wekyb3d8bbwe",
            "winget",
            "Microsoft.PreIndexed.Package"))
      ]);

    return JsonSerializer.Serialize(document, new JsonSerializerOptions { WriteIndented = true });
  }

  private sealed record WingetFile(
    [property: JsonPropertyName("$schema")] string Schema,
    [property: JsonPropertyName("CreationDate")] string CreationDate,
    [property: JsonPropertyName("Sources")] IReadOnlyList<WingetSource> Sources);

  private sealed record WingetSource(
    [property: JsonPropertyName("Packages")] IReadOnlyList<WingetPackageEntry> Packages,
    [property: JsonPropertyName("SourceDetails")] WingetSourceDetails SourceDetails);

  private sealed record WingetPackageEntry(
    [property: JsonPropertyName("PackageIdentifier")] string PackageIdentifier,
    [property: JsonPropertyName("Version")] string Version);

  private sealed record WingetSourceDetails(
    [property: JsonPropertyName("Argument")] string Argument,
    [property: JsonPropertyName("Identifier")] string Identifier,
    [property: JsonPropertyName("Name")] string Name,
    [property: JsonPropertyName("Type")] string Type);

  public static string SanitizeName(string name)
  {
    string trimmed = (name ?? string.Empty).Trim();
    if (trimmed.Length == 0)
    {
      trimmed = "snapshot";
    }

    char[] invalid = Path.GetInvalidFileNameChars();
    var builder = new StringBuilder(trimmed.Length);
    foreach (char symbol in trimmed)
    {
      builder.Append(Array.IndexOf(invalid, symbol) >= 0 ? '-' : symbol);
    }

    string result = builder.ToString().Trim().Trim('.');
    return result.Length == 0 ? "snapshot" : result;
  }
}

