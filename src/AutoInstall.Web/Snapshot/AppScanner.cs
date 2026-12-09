using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace AutoInstall.Web.Snapshot;

/// <summary>Одна программа, которую можно перенести на чистую систему.</summary>
public sealed record InstalledApp(string Id, string Name, string Version, string Source);

/// <summary>Результат сканирования: список программ и состояние winget.</summary>
public sealed record AppScanResult(
  bool WingetFound,
  string? WingetVersion,
  string? Error,
  IReadOnlyList<InstalledApp> Apps,
  long ElapsedMs);

/// <summary>
/// Собирает программы, установленные на этой машине, оставляя только те, для
/// которых есть пакет winget: остальные перенести автоматически нельзя, поэтому
/// они сознательно не попадают в снимок.
/// </summary>
public static partial class AppScanner
{
  // Сегменты идентификатора, которые обозначают издателя, а не программу:
  // по ним нельзя сопоставить запись из списка установленных программ.
  private static readonly HashSet<string> Vendors = new(StringComparer.OrdinalIgnoreCase)
  {
    "microsoft", "google", "adobe", "mozilla", "oracle", "intel", "nvidia",
    "realtek", "apple", "amazon", "jetbrains", "samsung", "dell", "hp",
    "lenovo", "asus", "acer", "cisco", "vmware", "parallels", "github",
    "python", "nodejs", "opensource", "the", "org", "com"
  };

  // Хвосты идентификатора, которые не являются частью названия программы.
  private static readonly HashSet<string> Suffixes = new(StringComparer.OrdinalIgnoreCase)
  {
    "x64", "x86", "arm64", "arm", "exe", "app", "beta", "preview", "stable",
    "ru", "en", "de", "fr", "es", "it", "ja", "zh", "ko", "pt", "pl", "tr",
    "nl", "sv", "cs", "uk", "kk", "cn", "tw", "msi", "zip"
  };

  public static AppScanResult Scan(IReadOnlyList<WingetPackage>? known = null)
  {
    var watch = Stopwatch.StartNew();
    WingetStatus status = WingetClient.GetStatus();
    if (!status.Found && known is null)
    {
      return new AppScanResult(false, status.Version, status.Error, [], watch.ElapsedMilliseconds);
    }

    try
    {
      IReadOnlyList<WingetPackage> packages = known ?? WingetClient.Export();
      Dictionary<string, string> installed = ReadInstalledNames();
      var apps = new List<InstalledApp>(packages.Count);
      foreach (WingetPackage package in packages)
      {
        apps.Add(new InstalledApp(
          package.Id,
          MatchName(package.Id, installed),
          package.Version,
          package.Source));
      }

      apps.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.CurrentCultureIgnoreCase));
      return new AppScanResult(true, status.Version, null, apps, watch.ElapsedMilliseconds);
    }
    catch (Exception exception)
    {
      return new AppScanResult(true, status.Version, exception.Message, [], watch.ElapsedMilliseconds);
    }
  }

  private static string MatchName(string id, Dictionary<string, string> installed)
  {
    string[] segments = id.Split('.', StringSplitOptions.RemoveEmptyEntries);
    for (int index = segments.Length - 1; index >= 0; index--)
    {
      string segment = Normalize(segments[index]);
      if (segment.Length < 3 || Vendors.Contains(segments[index]))
      {
        continue;
      }

      if (installed.TryGetValue(segment, out string? exact))
      {
        return exact;
      }
    }

    return PrettyName(segments);
  }

  /// <summary>
  /// Человеческое имя из идентификатора: отбрасывает издателя и языковые хвосты
  /// и разбивает слитные слова («VisualStudioCode» → «Visual Studio Code»).
  /// </summary>
  private static string PrettyName(string[] segments)
  {
    var parts = new List<string>();
    foreach (string segment in segments)
    {
      if (segment.Length < 3 ||
          segment.All(char.IsDigit) ||
          Vendors.Contains(segment) ||
          Suffixes.Contains(segment))
      {
        continue;
      }

      if (parts.Count > 0 && string.Equals(parts[^1], segment, StringComparison.OrdinalIgnoreCase))
      {
        continue;
      }

      parts.Add(segment);
    }

    if (parts.Count == 0)
    {
      parts.Add(segments.OrderByDescending(segment => segment.Length).First());
    }

    return CamelBoundary().Replace(string.Join(' ', parts), " ");
  }

  private static Dictionary<string, string> ReadInstalledNames()
  {
    var names = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach ((RegistryHive hive, RegistryView view) in new[]
    {
      (RegistryHive.LocalMachine, RegistryView.Registry64),
      (RegistryHive.LocalMachine, RegistryView.Registry32),
      (RegistryHive.CurrentUser, RegistryView.Registry64)
    })
    {
      try
      {
        using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view);
        using RegistryKey? uninstall = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
        if (uninstall is null)
        {
          continue;
        }

        foreach (string name in uninstall.GetSubKeyNames())
        {
          using RegistryKey? entry = uninstall.OpenSubKey(name);
          if (entry is null || IsServiceEntry(entry))
          {
            continue;
          }

          if (entry.GetValue("DisplayName") is not string display || display.Length == 0)
          {
            continue;
          }

          names.TryAdd(Normalize(display), display);
        }
      }
      catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException)
      {
        // Ветка недоступна — пропускаем, это только украшение списка.
      }
    }

    return names;
  }

  private static bool IsServiceEntry(RegistryKey entry)
  {
    if (entry.GetValue("SystemComponent") is int component && component == 1)
    {
      return true;
    }

    if (entry.GetValue("ParentKeyName") is string parent && parent.Length > 0)
    {
      return true;
    }

    return entry.GetValue("ReleaseType") is string type &&
      (type.Contains("Update", StringComparison.OrdinalIgnoreCase) ||
       type.Contains("Hotfix", StringComparison.OrdinalIgnoreCase) ||
       type.Contains("ServicePack", StringComparison.OrdinalIgnoreCase));
  }

  private static string Normalize(string value) =>
    new string(value.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

  [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
  private static partial Regex CamelBoundary();
}
