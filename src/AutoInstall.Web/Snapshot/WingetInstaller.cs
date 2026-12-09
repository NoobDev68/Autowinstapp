using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;

namespace AutoInstall.Web.Snapshot;

/// <summary>
/// Устанавливает App Installer (winget), если его нет в системе.
/// Сначала пробуется официальный бандл с aka.ms/getwinget, а если системе не
/// хватает зависимостей (частая картина на Windows 10) — они скачиваются из
/// релиза winget-cli и ставятся перед бандлом.
/// </summary>
internal static class WingetInstaller
{
  private const string BundleUrl = "https://aka.ms/getwinget";
  private const string ReleaseApi = "https://api.github.com/repos/microsoft/winget-cli/releases/latest";

  /// <summary>Возвращает null при успехе или текст ошибки.</summary>
  public static string? Ensure()
  {
    string folder = Path.Combine(Path.GetTempPath(), "Autowinstapp", "winget-setup");
    try
    {
      Directory.CreateDirectory(folder);
      string bundle = Path.Combine(folder, "AppInstaller.msixbundle");
      using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
      http.DefaultRequestHeaders.UserAgent.ParseAdd("Autowinstapp");

      Download(http, BundleUrl, bundle);

      string? error = AddPackage(bundle);
      if (error is null || WaitForPackage(TimeSpan.FromSeconds(30)))
      {
        return null;
      }

      // Скорее всего не хватает зависимостей (VCLibs/UI.Xaml) — берём их из
      // релиза winget-cli и повторяем.
      string? dependenciesError = InstallDependencies(http, folder);
      if (dependenciesError is not null)
      {
        return error + " Зависимости: " + dependenciesError;
      }

      error = AddPackage(bundle);
      if (error is null || WaitForPackage(TimeSpan.FromSeconds(30)))
      {
        return null;
      }

      return error;
    }
    catch (Exception exception)
    {
      return exception.GetType().Name + ": " + exception.Message;
    }
    finally
    {
      try
      {
        Directory.Delete(folder, recursive: true);
      }
      catch (Exception)
      {
        // Папку уберёт система.
      }
    }
  }

  private static void Download(HttpClient http, string url, string path)
  {
    using HttpResponseMessage response = http.GetAsync(url).GetAwaiter().GetResult();
    response.EnsureSuccessStatusCode();
    using Stream source = response.Content.ReadAsStream();
    using FileStream target = File.Create(path);
    source.CopyTo(target);
  }

  private static string? InstallDependencies(HttpClient http, string folder)
  {
    try
    {
      using JsonDocument release = JsonDocument.Parse(
        http.GetStringAsync(ReleaseApi).GetAwaiter().GetResult());
      if (!release.RootElement.TryGetProperty("assets", out JsonElement assets))
      {
        return "в релизе winget-cli нет списка файлов";
      }

      string? archiveUrl = null;
      foreach (JsonElement asset in assets.EnumerateArray())
      {
        string? name = asset.TryGetProperty("name", out JsonElement nameElement) ? nameElement.GetString() : null;
        if (name is not null && name.EndsWith("Dependencies.zip", StringComparison.OrdinalIgnoreCase))
        {
          archiveUrl = asset.TryGetProperty("browser_download_url", out JsonElement urlElement)
            ? urlElement.GetString()
            : null;
        }
      }

      if (archiveUrl is null)
      {
        return "в релизе winget-cli нет архива зависимостей";
      }

      string archive = Path.Combine(folder, "dependencies.zip");
      Download(http, archiveUrl, archive);
      string unpacked = Path.Combine(folder, "dependencies");
      Directory.CreateDirectory(unpacked);
      ZipFile.ExtractToDirectory(archive, unpacked, overwriteFiles: true);

      // Ставим только x64-зависимости (VCLibs, WindowsAppRuntime): ARM и x86
      // этой машине не нужны. Если x64 не нашлось — берём всё, кроме ARM.
      string[] all = Directory
        .EnumerateFiles(unpacked, "*.appx", SearchOption.AllDirectories)
        .Where(path => !Path.GetFileName(path).Contains("arm", StringComparison.OrdinalIgnoreCase))
        .OrderBy(path => path)
        .ToArray();
      string[] packages = all.Where(path => Path.GetFileName(path).Contains("_x64", StringComparison.OrdinalIgnoreCase)).ToArray();
      if (packages.Length == 0)
      {
        packages = all;
      }

      if (packages.Length == 0)
      {
        return "в архиве зависимостей не нашлись пакеты .appx";
      }

      foreach (string package in packages)
      {
        string? error = AddPackage(package);
        if (error is not null && !error.Contains("0x80073CF3", StringComparison.OrdinalIgnoreCase))
        {
          return Path.GetFileName(package) + ": " + error;
        }
      }

      return null;
    }
    catch (Exception exception)
    {
      return exception.GetType().Name + ": " + exception.Message;
    }
  }

  private static string? AddPackage(string path)
  {
    try
    {
      string command =
        "try { Add-AppxPackage -Path '" + path + "' -ErrorAction Stop } " +
        "catch { Write-Output $_.Exception.Message; exit 1 }";
      var startInfo = new ProcessStartInfo(
        "powershell.exe",
        "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + command + "\"")
      {
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        CreateNoWindow = true
      };
      using Process process = Process.Start(startInfo)
        ?? throw new InvalidOperationException("не удалось запустить PowerShell");
      string output = process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd();
      process.WaitForExit(600_000);
      return process.ExitCode == 0 ? null : output.Trim();
    }
    catch (Exception exception)
    {
      return exception.GetType().Name + ": " + exception.Message;
    }
  }

  private static bool WaitForPackage(TimeSpan timeout)
  {
    DateTime deadline = DateTime.UtcNow + timeout;
    while (DateTime.UtcNow < deadline)
    {
      if (WingetClient.GetStatus().Version is not null)
      {
        return true;
      }

      Thread.Sleep(TimeSpan.FromSeconds(2));
    }

    return false;
  }
}
