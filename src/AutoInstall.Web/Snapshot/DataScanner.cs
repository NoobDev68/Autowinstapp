using System.Text;

namespace AutoInstall.Web.Snapshot;

/// <summary>Папка с данными программы.</summary>
public sealed record DataFolder(string Path, string Kind, long SizeBytes, bool Suggested, bool Truncated);

/// <summary>Найденные папки одной программы.</summary>
public sealed record AppData(string AppId, string AppName, IReadOnlyList<DataFolder> Folders);

/// <summary>Результат поиска данных программ.</summary>
public sealed record DataScanResult(bool Ok, string? Error, IReadOnlyList<AppData> Apps);

/// <summary>
/// Ищет папки программ в профиле пользователя. Сопоставление идёт по словам из
/// идентификатора и названия winget-пакета, поэтому «Mozilla.Thunderbird»
/// находит и <c>%APPDATA%\Thunderbird</c>, и <c>%LOCALAPPDATA%\Thunderbird</c>.
/// </summary>
public static class DataScanner
{
  private const long SizeLimit = 8L * 1024 * 1024 * 1024;
  private const int FileLimit = 200_000;
  private const long SuggestLimit = 2L * 1024 * 1024 * 1024;

  // Служебные папки, которые не являются данными конкретной программы.
  private static readonly HashSet<string> ServiceFolders = new(StringComparer.OrdinalIgnoreCase)
  {
    "Microsoft", "Packages", "Temp", "Temporary Internet Files", "CrashDumps",
    "D3DSCache", "Windows", "Programs", "ConnectedDevicesPlatform", "Comms",
    "ElevatedDiagnostics", "PlaceholderTileLogoFolder", "Publishers", "VirtualStore",
    "Packages", "TempState", "GroupPolicyUsers"
  };

  // Кэши и журналы внутри папок программ: это и есть «мусор», который не переносим.
  private static readonly HashSet<string> SkipFolders = new(StringComparer.OrdinalIgnoreCase)
  {
    "Cache", "Cache2", "cache2", "Caches", "GPUCache", "GrShaderCache", "ShaderCache",
    "Code Cache", "CacheStorage", "Service Worker", "Crashpad", "Crash Reports",
    "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache", "logs", "Logs", "log",
    "Temp", "tmp", "Dumps", "blob_storage", "component_crx_cache", "extensions_crx_cache",
    "optimization_guide_model_store", "Safe Browsing", "Segmentation Platform"
  };

  private static readonly HashSet<string> SkipExtensions = new(StringComparer.OrdinalIgnoreCase)
  {
    ".log", ".tmp", ".etl", ".dmp", ".old", ".bak"
  };

  public static DataScanResult Scan(IReadOnlyList<(string Id, string Name)> apps)
  {
    try
    {
      string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
      string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

      List<(string Path, string Kind)> roots =
      [
        .. TopLevel(roaming).Select(path => (path, "roaming")),
        .. TopLevel(local).Where(path => !path.EndsWith(@"\Programs", StringComparison.OrdinalIgnoreCase))
          .Select(path => (path, "local"))
      ];

      var result = new List<AppData>(apps.Count);
      foreach ((string id, string name) in apps)
      {
        string[] tokens = Tokens(id, name);
        var folders = new List<DataFolder>();
        foreach ((string path, string kind) in roots)
        {
          string folderName = Path.GetFileName(path);
          if (ServiceFolders.Contains(folderName))
          {
            continue;
          }

          string normalized = Normalize(folderName);
          if (normalized.Length < 3 || !tokens.Any(token => normalized.Contains(token, StringComparison.Ordinal)))
          {
            continue;
          }

          (long size, bool truncated) = Measure(path);
          bool exact = tokens.Any(token => string.Equals(token, normalized, StringComparison.Ordinal));
          folders.Add(new DataFolder(path, kind, size, exact && size <= SuggestLimit, truncated));
        }

        folders.Sort((left, right) =>
          left.Kind == right.Kind
            ? right.SizeBytes.CompareTo(left.SizeBytes)
            : string.Compare(left.Kind, right.Kind, StringComparison.Ordinal));
        result.Add(new AppData(id, name, folders));
      }

      return new DataScanResult(true, null, result);
    }
    catch (Exception exception)
    {
      return new DataScanResult(false, exception.Message, []);
    }
  }

  /// <summary>Копирует выбранные папки в пакет и возвращает список скопированного.</summary>
  public static IReadOnlyList<PackageDataItem> Copy(
    string packagePath,
    IEnumerable<(string AppId, string AppName, string Path, string Kind)> selected,
    Action<long>? onCopied = null)
  {
    var copied = new List<PackageDataItem>();
    string dataRoot = Path.Combine(packagePath, "data");
    Directory.CreateDirectory(dataRoot);

    foreach ((string appId, string appName, string path, string kind) in selected)
    {
      if (!Directory.Exists(path))
      {
        continue;
      }

      string target = Path.Combine(dataRoot, SafeName(appId), kind, Path.GetFileName(path));
      long bytes = CopyTree(path, target, onCopied);
      copied.Add(new PackageDataItem(appId, appName, path, kind, bytes));
    }

    return copied;
  }

  private static long CopyTree(string source, string target, Action<long>? onCopied)
  {
    Directory.CreateDirectory(target);
    long total = 0;
    var pending = new Stack<(string Source, string Target)>();
    pending.Push((source, target));

    while (pending.Count > 0)
    {
      (string currentSource, string currentTarget) = pending.Pop();
      Directory.CreateDirectory(currentTarget);

      foreach (string file in Directory.EnumerateFiles(currentSource))
      {
        if (SkipExtensions.Contains(Path.GetExtension(file)))
        {
          continue;
        }

        var info = new FileInfo(file);
        if (info.Length > 20L * 1024 * 1024 &&
            info.Extension.ToLowerInvariant() is ".exe" or ".msi" or ".msix" or ".msixbundle")
        {
          // Установщики и обновления, осевшие в папке данных, — не настройки.
          continue;
        }

        string destination = Path.Combine(currentTarget, Path.GetFileName(file));
        try
        {
          using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
          using (var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None))
          {
            input.CopyTo(output);
          }
          total += new FileInfo(destination).Length;
          onCopied?.Invoke(new FileInfo(destination).Length);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
          // Занятый или недоступный файл пропускаем: данные не должны ломать снимок.
        }
      }

      foreach (string directory in Directory.EnumerateDirectories(currentSource))
      {
        if (SkipFolders.Contains(Path.GetFileName(directory)))
        {
          continue;
        }

        pending.Push((directory, Path.Combine(currentTarget, Path.GetFileName(directory))));
      }
    }

    return total;
  }

  private static IEnumerable<string> TopLevel(string root)
  {
    if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
    {
      yield break;
    }

    foreach (string path in Directory.EnumerateDirectories(root))
    {
      yield return path;
    }
  }

  private static (long Size, bool Truncated) Measure(string path)
  {
    long total = 0;
    int files = 0;
    var pending = new Stack<string>();
    pending.Push(path);
    try
    {
      while (pending.Count > 0)
      {
        string current = pending.Pop();
        foreach (string file in Directory.EnumerateFiles(current))
        {
          total += new FileInfo(file).Length;
          files++;
          if (files >= FileLimit || total >= SizeLimit)
          {
            return (total, true);
          }
        }
        foreach (string directory in Directory.EnumerateDirectories(current))
        {
          pending.Push(directory);
        }
      }
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      return (total, true);
    }

    return (total, false);
  }

  private static string[] Tokens(string id, string name)
  {
    return (id + " " + name)
      .Split(['.', '-', '_', ' ', '+', '(', ')'], StringSplitOptions.RemoveEmptyEntries)
      .Select(Normalize)
      .Where(token => token.Length >= 4)
      .Distinct()
      .ToArray();
  }

  private static string Normalize(string value) =>
    new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

  private static string SafeName(string value)
  {
    var builder = new StringBuilder(value.Length);
    foreach (char symbol in value)
    {
      builder.Append(char.IsLetterOrDigit(symbol) || symbol is '.' or '-' or '_' ? symbol : '_');
    }
    return builder.ToString();
  }
}
