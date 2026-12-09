using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace AutoInstall.Web.Snapshot;

/// <summary>Что из «дополнительного» попало в пакет.</summary>
public sealed record PackageExtras(
  int Fonts,
  bool Cursors,
  int Sounds,
  string? Theme,
  bool Avatar,
  bool LockScreen,
  int Tasks,
  int Services,
  int Env,
  int Wifi,
  bool Power)
{
  public static readonly PackageExtras Empty = new(0, false, 0, null, false, false, 0, 0, 0, 0, false);

  [JsonIgnore]
  public bool Any => Fonts > 0 || Cursors || Sounds > 0 || Theme is not null || Avatar || LockScreen ||
    Tasks > 0 || Services > 0 || Env > 0 || Wifi > 0 || Power;
}

public sealed record FontItem(string Name, string File);

public sealed record CursorItem(string Name, string File);

public sealed record SoundItem(string Key, string Name, string File);

public sealed record ThemeItem(string File);

public sealed record AvatarItem(string RegName, string File);

public sealed record LockScreenItem(string File);

public sealed record TaskItem(string Name, string Path, string File);

public sealed record ServiceItem(string Name, string DisplayName, int Start);

public sealed record EnvItem(string Scope, string Name, string Value);

public sealed record PowerItem(
  string? Scheme,
  int MonitorAc,
  int MonitorDc,
  int SleepAc,
  int SleepDc,
  int? ButtonAc,
  int? ButtonDc,
  bool Hibernate);

/// <summary>
/// Дополнительный перенос, который не помещается в обычные параметры реестра:
/// шрифты, курсоры, звуковая схема, тема, аватар, экран блокировки, задачи
/// планировщика, службы, переменные среды, Wi-Fi профили и питание.
/// </summary>
public static class ExtrasCapture
{
  public const string FontsFolder = "fonts";
  public const string CursorsFolder = "cursors";
  public const string SoundsFolder = "sounds";
  public const string ThemeFolder = "theme";
  public const string AvatarFolder = "avatar";
  public const string LockScreenFolder = "lockscreen";
  public const string TasksFolder = "tasks";
  public const string WifiFolder = "wifi";

  private static readonly JsonSerializerOptions Json = new()
  {
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
  };

  public static PackageExtras Capture(string packagePath, Action<long>? onCopied = null)
  {
    int fonts = CaptureFonts(packagePath, onCopied);
    bool cursors = CaptureCursors(packagePath, onCopied);
    int sounds = CaptureSounds(packagePath, onCopied);
    string? theme = CaptureTheme(packagePath);
    bool avatar = CaptureAvatar(packagePath);
    bool lockScreen = CaptureLockScreen(packagePath);
    int tasks = CaptureTasks(packagePath);
    int services = CaptureServices(packagePath);
    int env = CaptureEnvironment(packagePath);
    int wifi = CaptureWifi(packagePath);
    bool power = CapturePower(packagePath);

    return new PackageExtras(fonts, cursors, sounds, theme, avatar, lockScreen, tasks, services, env, wifi, power);
  }

  private static void WriteJson(string packagePath, string name, object value)
  {
    File.WriteAllText(
      Path.Combine(packagePath, name),
      JsonSerializer.Serialize(value, Json),
      new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
  }

  private static string UniqueFile(string folder, string fileName)
  {
    Directory.CreateDirectory(folder);
    string candidate = Path.Combine(folder, fileName);
    if (!File.Exists(candidate))
    {
      return candidate;
    }

    string stem = Path.GetFileNameWithoutExtension(fileName);
    string extension = Path.GetExtension(fileName);
    for (int index = 2; ; index++)
    {
      candidate = Path.Combine(folder, $"{stem}-{index}{extension}");
      if (!File.Exists(candidate))
      {
        return candidate;
      }
    }
  }

  private static int CaptureFonts(string packagePath, Action<long>? onCopied)
  {
    try
    {
      List<(string Name, string Source)> sources = FontSources();
      if (sources.Count == 0)
      {
        return 0;
      }

      var items = new List<FontItem>();
      string folder = Path.Combine(packagePath, FontsFolder);

      foreach ((string name, string source) in sources)
      {
        string target = UniqueFile(folder, Path.GetFileName(source));
        File.Copy(source, target, overwrite: true);
        onCopied?.Invoke(new FileInfo(target).Length);
        items.Add(new FontItem(name, Path.GetFileName(target)));
      }

      WriteJson(packagePath, "fonts.json", items);
      return items.Count;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
      return 0;
    }
  }

  private static List<(string Name, string Source)> FontSources()
  {
    var sources = new List<(string Name, string Source)>();
    using RegistryKey? key = RegistryKey
      .OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default)
      .OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Fonts");
    if (key is null)
    {
      return sources;
    }

    string userFonts = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
      @"Microsoft\Windows\Fonts");

    foreach (string name in key.GetValueNames())
    {
      if (key.GetValue(name) is not string value || value.Length == 0)
      {
        continue;
      }

      string source = Path.IsPathRooted(value) ? value : Path.Combine(userFonts, value);
      if (!File.Exists(source))
      {
        continue;
      }

      sources.Add((name, source));
    }

    return sources;
  }

  private static bool CaptureCursors(string packagePath, Action<long>? onCopied)
  {
    try
    {
      List<(string Name, string Source)> sources = CursorSources();
      if (sources.Count == 0)
      {
        return false;
      }

      var items = new List<CursorItem>();
      string folder = Path.Combine(packagePath, CursorsFolder);

      foreach ((string name, string source) in sources)
      {
        string target = UniqueFile(folder, Path.GetFileName(source));
        File.Copy(source, target, overwrite: true);
        onCopied?.Invoke(new FileInfo(target).Length);
        items.Add(new CursorItem(name, Path.GetFileName(target)));
      }

      WriteJson(packagePath, "cursors.json", items);
      return true;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
      return false;
    }
  }

  private static List<(string Name, string Source)> CursorSources()
  {
    var sources = new List<(string Name, string Source)>();
    using RegistryKey? key = RegistryKey
      .OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default)
      .OpenSubKey(@"Control Panel\Cursors");
    if (key is null)
    {
      return sources;
    }

    foreach (string name in key.GetValueNames())
    {
      if (key.GetValue(name) is not string value || value.Length == 0)
      {
        continue;
      }
      if (!value.EndsWith(".cur", StringComparison.OrdinalIgnoreCase) &&
          !value.EndsWith(".ani", StringComparison.OrdinalIgnoreCase))
      {
        continue;
      }
      if (!File.Exists(value))
      {
        continue;
      }

      sources.Add((name, value));
    }

    return sources;
  }

  private static int CaptureSounds(string packagePath, Action<long>? onCopied)
  {
    try
    {
      List<(string Key, string Source)> sources = SoundSources();
      if (sources.Count == 0)
      {
        return 0;
      }

      var items = new List<SoundItem>();
      string folder = Path.Combine(packagePath, SoundsFolder);

      foreach ((string key, string source) in sources)
      {
        string target = UniqueFile(folder, Path.GetFileName(source));
        File.Copy(source, target, overwrite: true);
        onCopied?.Invoke(new FileInfo(target).Length);
        items.Add(new SoundItem(key, "(default)", Path.GetFileName(target)));
      }

      WriteJson(packagePath, "sounds.json", items);
      return items.Count;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
      return 0;
    }
  }

  private static List<(string Key, string Source)> SoundSources()
  {
    var sources = new List<(string Key, string Source)>();
    string media = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.Windows),
      "Media");
    const string root = @"AppEvents\Schemes";

    using RegistryKey baseKey = RegistryKey
      .OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default);
    using RegistryKey? schemes = baseKey.OpenSubKey(root);
    if (schemes is null)
    {
      return sources;
    }

    foreach (string path in EnumerateSchemeKeys(schemes, root))
    {
      using RegistryKey? eventKey = baseKey.OpenSubKey(path);
      if (eventKey?.GetValue(null) is not string value || value.Length == 0)
      {
        continue;
      }
      if (!value.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || !File.Exists(value))
      {
        continue;
      }
      // Стандартные звуки Windows есть на любой машине — их не копируем.
      if (value.StartsWith(media, StringComparison.OrdinalIgnoreCase))
      {
        continue;
      }

      sources.Add((path, value));
    }

    return sources;
  }

  /// <summary>Сколько байт займут шрифты, курсоры и звуки.</summary>
  public static long Measure()
  {
    return MeasureSources(FontSources) + MeasureSources(CursorSources) + MeasureSources(SoundSources);
  }

  private static long MeasureSources(Func<List<(string, string)>> sources)
  {
    long total = 0;
    try
    {
      foreach ((string _, string source) in sources())
      {
        try
        {
          total += new FileInfo(source).Length;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
      }
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
    }

    return total;
  }

  private static IEnumerable<string> EnumerateSchemeKeys(RegistryKey key, string path)
  {
    foreach (string name in key.GetSubKeyNames())
    {
      string child = path + @"\" + name;
      if (name.EndsWith(".Current", StringComparison.OrdinalIgnoreCase))
      {
        yield return child;
        continue;
      }

      using RegistryKey? sub = key.OpenSubKey(name);
      if (sub is null)
      {
        continue;
      }
      foreach (string nested in EnumerateSchemeKeys(sub, child))
      {
        yield return nested;
      }
    }
  }

  private static string? CaptureTheme(string packagePath)
  {
    try
    {
      using RegistryKey? key = RegistryKey
        .OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default)
        .OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes");
      if (key?.GetValue("CurrentTheme") is not string value || !File.Exists(value))
      {
        return null;
      }

      string folder = Path.Combine(packagePath, ThemeFolder);
      string target = UniqueFile(folder, Path.GetFileName(value));
      File.Copy(value, target, overwrite: true);
      string name = Path.GetFileName(target);
      WriteJson(packagePath, "theme.json", new ThemeItem(name));
      return name;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
      return null;
    }
  }

  private static bool CaptureAvatar(string packagePath)
  {
    try
    {
      string folder = Path.Combine(packagePath, AvatarFolder);
      string source = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Windows\AccountPictures");
      string? sid = WindowsIdentity.GetCurrent().User?.Value;

      var items = new List<AvatarItem>();
      if (Directory.Exists(source))
      {
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
          string extension = Path.GetExtension(file);
          if (!extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
              !extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) &&
              !extension.Equals(".png", StringComparison.OrdinalIgnoreCase) &&
              !extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase))
          {
            continue;
          }
          string target = UniqueFile(folder, Path.GetFileName(file));
          File.Copy(file, target, overwrite: true);
          items.Add(new AvatarItem(string.Empty, Path.GetFileName(target)));
        }
      }

      if (!string.IsNullOrWhiteSpace(sid))
      {
        using RegistryKey? pictures = RegistryKey
          .OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default)
          .OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + sid);
        if (pictures is not null)
        {
          foreach (string name in pictures.GetValueNames())
          {
            if (pictures.GetValue(name) is not string value || !File.Exists(value))
            {
              continue;
            }
            string? copied = items
              .Select(item => item.File)
              .FirstOrDefault(file => string.Equals(file, Path.GetFileName(value), StringComparison.OrdinalIgnoreCase));
            if (copied is null)
            {
              copied = Path.GetFileName(UniqueFile(folder, Path.GetFileName(value)));
              File.Copy(value, Path.Combine(folder, copied), overwrite: true);
            }
            items.Add(new AvatarItem(name, copied));
          }
        }
      }

      if (items.Count == 0)
      {
        return false;
      }

      WriteJson(packagePath, "avatar.json", items);
      return true;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
      return false;
    }
  }

  private static bool CaptureLockScreen(string packagePath)
  {
    try
    {
      string? source = null;
      using (RegistryKey? policy = RegistryKey
        .OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default)
        .OpenSubKey(@"SOFTWARE\Microsoft\Policies\PersonalizationCSP"))
      {
        if (policy?.GetValue("LockScreenImagePath") is string policyPath && File.Exists(policyPath))
        {
          source = policyPath;
        }
      }

      if (source is null)
      {
        string cached = Path.Combine(
          Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
          @"Microsoft\Windows\Themes\CachedFiles");
        if (Directory.Exists(cached))
        {
          source = Directory.EnumerateFiles(cached, "LockScreen_*").FirstOrDefault();
        }
      }

      if (source is null || !File.Exists(source))
      {
        return false;
      }

      string folder = Path.Combine(packagePath, LockScreenFolder);
      string target = UniqueFile(folder, "lockscreen" + Path.GetExtension(source));
      File.Copy(source, target, overwrite: true);
      WriteJson(packagePath, "lockscreen.json", new LockScreenItem(Path.GetFileName(target)));
      return true;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
      return false;
    }
  }

  private static int CaptureTasks(string packagePath)
  {
    try
    {
      string folder = Path.Combine(packagePath, TasksFolder);
      Directory.CreateDirectory(folder);
      string script =
        "$items = @(Get-ScheduledTask | Where-Object { $_.TaskPath -notlike '\\Microsoft*' -and $_.TaskPath -notlike '\\SoftLanding*' } | ForEach-Object {" +
        "  $safe = (($_.TaskPath + $_.TaskName) -replace '[\\\\/:*?\"<>|]', '_');" +
        "  $xml = Export-ScheduledTask -TaskName $_.TaskName -TaskPath $_.TaskPath;" +
        "  if ($xml) {" +
        "    Set-Content -LiteralPath (Join-Path $env:AW_TASKS ($safe + '.xml')) -Value $xml -Encoding Unicode;" +
        "    [pscustomobject]@{ name = $_.TaskName; path = $_.TaskPath; file = ($safe + '.xml') }" +
        "  }" +
        "});" +
        "$lines = @($items | ForEach-Object { $_ | ConvertTo-Json -Compress });" +
        "Set-Content -LiteralPath (Join-Path $env:AW_TASKS 'tasks.json') -Value ('[' + ($lines -join ',') + ']') -Encoding UTF8";
      if (!RunPowerShell(script, folder))
      {
        return 0;
      }

      string json = Path.Combine(folder, "tasks.json");
      if (!File.Exists(json))
      {
        return 0;
      }

      var items = JsonSerializer.Deserialize<List<TaskItemDto>>(File.ReadAllText(json), JsonOptions()) ?? [];
      var tasks = items
        .Where(item => !string.IsNullOrWhiteSpace(item.File) && File.Exists(Path.Combine(folder, item.File!)))
        .Select(item => new TaskItem(item.Name ?? string.Empty, item.Path ?? "\\", item.File!))
        .ToList();
      if (tasks.Count == 0)
      {
        return 0;
      }

      WriteJson(packagePath, "tasks.json", tasks);
      File.Delete(json);
      return tasks.Count;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
      return 0;
    }
  }

  private static int CaptureServices(string packagePath)
  {
    try
    {
      var items = new List<ServiceItem>();
      using RegistryKey? services = RegistryKey
        .OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default)
        .OpenSubKey(@"SYSTEM\CurrentControlSet\Services");
      if (services is null)
      {
        return 0;
      }

      foreach (string name in services.GetSubKeyNames())
      {
        using RegistryKey? service = services.OpenSubKey(name);
        if (service is null)
        {
          continue;
        }
        if (service.GetValue("ImagePath") is not string image || image.Length == 0)
        {
          continue;
        }
        string expanded = Environment.ExpandEnvironmentVariables(image).ToLowerInvariant();
        if (expanded.Contains("system32") || expanded.Contains("syswow64") ||
            expanded.Contains(@"\windows\") || expanded.Contains("%systemroot%") ||
            expanded.Contains("svchost"))
        {
          continue;
        }
        if (service.GetValue("Start") is not int start || start is < 2 or > 4)
        {
          continue;
        }

        string display = service.GetValue("DisplayName") as string ?? name;
        items.Add(new ServiceItem(name, display, start));
      }

      if (items.Count == 0)
      {
        return 0;
      }

      WriteJson(packagePath, "services.json", items);
      return items.Count;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
      return 0;
    }
  }

  private static readonly HashSet<string> EnvironmentDeny = new(StringComparer.OrdinalIgnoreCase)
  {
    "Path", "PSModulePath", "TEMP", "TMP", "windir", "SystemRoot", "ComSpec", "PATHEXT", "OS",
    "PROCESSOR_ARCHITECTURE", "PROCESSOR_IDENTIFIER", "PROCESSOR_LEVEL", "PROCESSOR_REVISION",
    "NUMBER_OF_PROCESSORS", "DriverData", "ProgramData", "ProgramFiles", "ProgramFiles(x86)",
    "ProgramW6432", "CommonProgramFiles", "CommonProgramFiles(x86)", "CommonProgramW6432",
    "PUBLIC", "ALLUSERSPROFILE", "USERNAME", "USERPROFILE", "APPDATA", "LOCALAPPDATA",
    "HOMEDRIVE", "HOMEPATH", "USERDOMAIN", "USERDOMAIN_ROAMINGPROFILE", "COMPUTERNAME",
    "LOGONSERVER", "SESSIONNAME"
  };

  private static int CaptureEnvironment(string packagePath)
  {
    try
    {
      var items = new List<EnvItem>();
      ReadEnvironment(RegistryHive.CurrentUser, "User", items);
      ReadEnvironment(RegistryHive.LocalMachine, "Machine", items);
      if (items.Count == 0)
      {
        return 0;
      }

      WriteJson(packagePath, "env.json", items);
      return items.Count;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
      return 0;
    }
  }

  private static void ReadEnvironment(RegistryHive hive, string scope, List<EnvItem> items)
  {
    string path = hive == RegistryHive.CurrentUser
      ? "Environment"
      : @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";
    using RegistryKey? key = RegistryKey.OpenBaseKey(hive, RegistryView.Default).OpenSubKey(path);
    if (key is null)
    {
      return;
    }

    foreach (string name in key.GetValueNames())
    {
      if (string.IsNullOrWhiteSpace(name) || EnvironmentDeny.Contains(name) ||
          name.StartsWith("=", StringComparison.Ordinal))
      {
        continue;
      }

      object? value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
      if (value is string text && text.Length > 0)
      {
        items.Add(new EnvItem(scope, name, text));
      }
    }
  }

  private static int CaptureWifi(string packagePath)
  {
    try
    {
      string folder = Path.Combine(packagePath, WifiFolder);
      Directory.CreateDirectory(folder);
      var info = new ProcessStartInfo("netsh.exe")
      {
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true
      };
      info.ArgumentList.Add("wlan");
      info.ArgumentList.Add("export");
      info.ArgumentList.Add("profile");
      info.ArgumentList.Add("folder=" + folder);
      info.ArgumentList.Add("key=clear");
      using Process? process = Process.Start(info);
      if (process is null)
      {
        return 0;
      }
      process.StandardOutput.ReadToEnd();
      process.StandardError.ReadToEnd();
      process.WaitForExit(30000);

      int count = Directory.EnumerateFiles(folder, "*.xml").Count();
      if (count == 0)
      {
        Directory.Delete(folder, recursive: true);
      }
      return count;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
      return 0;
    }
  }

  private static bool CapturePower(string packagePath)
  {
    try
    {
      string? scheme = null;
      string output = RunPowerCfg(["/getactivescheme"]);
      var match = System.Text.RegularExpressions.Regex.Match(
        output, "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
      if (match.Success)
      {
        scheme = match.Value;
      }

      (int monitorAc, int monitorDc) = ReadIdleTimeouts("/q", "SCHEME_CURRENT", "SUB_VIDEO", "VIDEOIDLE");
      (int sleepAc, int sleepDc) = ReadIdleTimeouts("/q", "SCHEME_CURRENT", "SUB_SLEEP", "STANDBYIDLE");
      (int? buttonAc, int? buttonDc) = ReadButtonAction();

      using RegistryKey? powerKey = RegistryKey
        .OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default)
        .OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power");
      bool hibernate = powerKey?.GetValue("HibernateEnabled") is int enabled && enabled == 1;

      var item = new PowerItem(scheme, monitorAc, monitorDc, sleepAc, sleepDc, buttonAc, buttonDc, hibernate);
      bool captured = scheme is not null || monitorAc > 0 || sleepAc > 0 || buttonAc is not null;
      if (captured)
      {
        WriteJson(packagePath, "power.json", item);
      }
      return captured;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
    {
      return false;
    }
  }

  private static (int Ac, int Dc) ReadIdleTimeouts(string command, params string[] arguments)
  {
    var values = new List<long>();
    string output = RunPowerCfg([command, .. arguments]);
    foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(output, "0x([0-9a-fA-F]{1,8})"))
    {
      if (long.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.HexNumber, null, out long value) &&
          value is > 0 and < 86400 * 7)
      {
        values.Add(value);
      }
    }

    // Последние два значения в выводе — индексы для сети и батареи.
    int ac = values.Count >= 2 ? (int)values[^2] : 0;
    int dc = values.Count >= 2 ? (int)values[^1] : 0;
    return (ac, dc);
  }

  private static (int? Ac, int? Dc) ReadButtonAction()
  {
    var values = new List<long>();
    string output = RunPowerCfg(["/q", "SCHEME_CURRENT", "SUB_BUTTONS", "PBUTTONACTION"]);
    foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(output, "0x([0-9a-fA-F]{1,8})"))
    {
      if (long.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.HexNumber, null, out long value) &&
          value <= 4)
      {
        values.Add(value);
      }
    }

    if (values.Count < 2)
    {
      return (null, null);
    }
    return ((int)values[^2], (int)values[^1]);
  }

  private static string RunPowerCfg(string[] arguments)
  {
    var info = new ProcessStartInfo("powercfg.exe")
    {
      UseShellExecute = false,
      CreateNoWindow = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true
    };
    foreach (string argument in arguments)
    {
      info.ArgumentList.Add(argument);
    }

    using Process? process = Process.Start(info);
    if (process is null)
    {
      return string.Empty;
    }
    string output = process.StandardOutput.ReadToEnd();
    process.WaitForExit(15000);
    return output;
  }

  private static bool RunPowerShell(string script, string tasksFolder)
  {
    var info = new ProcessStartInfo("powershell.exe")
    {
      UseShellExecute = false,
      CreateNoWindow = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true
    };
    info.ArgumentList.Add("-NoProfile");
    info.ArgumentList.Add("-NonInteractive");
    info.ArgumentList.Add("-ExecutionPolicy");
    info.ArgumentList.Add("Bypass");
    info.ArgumentList.Add("-Command");
    info.ArgumentList.Add(script);
    info.Environment["AW_TASKS"] = tasksFolder;

    using Process? process = Process.Start(info);
    if (process is null)
    {
      return false;
    }
    process.StandardOutput.ReadToEnd();
    process.StandardError.ReadToEnd();
    process.WaitForExit(120000);
    return process.ExitCode == 0;
  }

  private sealed record TaskItemDto(string? Name, string? Path, string? File);

  private static JsonSerializerOptions JsonOptions() => new() { PropertyNameCaseInsensitive = true };
}
