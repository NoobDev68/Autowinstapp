using System.Diagnostics;
using System.Text.Json;
using AutoInstall.Core;
using Microsoft.Win32;

namespace AutoInstall.Web.Snapshot;

/// <summary>Пакет, который winget знает и умеет поставить.</summary>
public sealed record WingetPackage(string Id, string Version, string Source);

/// <summary>Состояние winget на этой машине.</summary>
public sealed record WingetStatus(bool Found, string? Version, string? Executable, string? Error = null);

/// <summary>
/// Обёртка над winget.exe. Список установленного берётся из <c>winget export</c>:
/// это единственный машинно-независимый формат (JSON) без разбора таблиц и без
/// зависимости от языка интерфейса.
///
/// Запуск winget из процесса с графическим интерфейсом на части систем не
/// срабатывает: пакет App Installer не активируется. Поэтому результат всегда
/// определяется по появлению файла, а не по коду возврата, и есть несколько
/// способов запуска: оболочка, отдельная консоль, прямой запуск и скрипт,
/// который поднимает собственную консоль.
/// </summary>
public static class WingetClient
{
  private const string PackagePrefix = "Microsoft.DesktopAppInstaller_";

  public static WingetStatus GetStatus()
  {
    string? executable = FindExecutable();
    string? version = FindPackageVersion();
    if (executable is null && version is null)
    {
      return new WingetStatus(false, null, null, "winget не установлен в системе.");
    }

    return new WingetStatus(true, version, executable);
  }

  public static IReadOnlyList<WingetPackage> Export()
  {
    string workspace = ExportFolder();
    string file = Path.Combine(workspace, "packages.json");
    string log = Path.Combine(workspace, "winget.log");
    string arguments =
      $"export -o \"{file}\" --include-versions --accept-source-agreements --disable-interactivity";

    var attempts = new List<(string Name, string? Error)>();

    // Короткая диагностика окружения: попадает в лог при неудаче.
    string environment =
      "cwd=" + Directory.GetCurrentDirectory() +
      " exists=" + Directory.Exists(Directory.GetCurrentDirectory()) +
      "; temp=" + Path.GetTempPath() +
      " exists=" + Directory.Exists(Path.GetTempPath()) +
      "; session=" + Process.GetCurrentProcess().SessionId +
      "; elevated=" + new System.Security.Principal.WindowsPrincipal(
        System.Security.Principal.WindowsIdentity.GetCurrent())
        .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    attempts.Add(("env", environment));

    // winget мог не быть установлен (типично для Windows 10): ставим его сами.
    string? installError = null;
    if (FindPackageVersion() is null)
    {
      installError = WingetInstaller.Ensure();
      if (installError is not null)
      {
        attempts.Add(("install", installError));
      }
    }

    string executable = LaunchTarget();
    DateTime deadline = DateTime.UtcNow.AddSeconds(45);

    // Первым делом — COM-интерфейс самого winget: он работает внутри процесса и
    // не зависит от запуска winget.exe (а именно запуск и ломается на части систем).
    string? comError = WingetComClient.TryList(out IReadOnlyList<WingetPackage> comPackages);
    attempts.Add(("com", comError));
    if (comError is null && comPackages.Count > 0)
    {
      return comPackages;
    }

    // Следом — задача планировщика: winget запускается в сессии службы, где
    // активация пакета App Installer проходит.
    if (DateTime.UtcNow < deadline && !File.Exists(file))
    {
      attempts.Add(("task", WingetTaskExport.Run(file, log)));
    }

    if (DateTime.UtcNow < deadline && !File.Exists(file))
    {
      attempts.Add(("export", TryExport(executable, arguments, file, deadline)));
    }

    if (!File.Exists(file))
    {
      // Последний шанс — готовый список, который пользователь мог получить сам.
      foreach (string ready in new[]
      {
        Path.Combine(workspace, "winget.json"),
        Path.Combine(Path.GetTempPath(), "winget.json")
      })
      {
        if (!File.Exists(ready) || DateTime.Now - File.GetLastWriteTime(ready) > TimeSpan.FromDays(7))
        {
          continue;
        }

        try
        {
          IReadOnlyList<WingetPackage> packages = Parse(File.ReadAllText(ready));
          if (packages.Count > 0)
          {
            return packages;
          }
        }
        catch (JsonException)
        {
          attempts.Add(("ready", "файл " + ready + " не разобрался"));
        }
      }
    }

    if (!File.Exists(file))
    {
      // Следы попыток остаются рядом со списком: по ним видно, что именно
      // не получилось, если winget на машине не запускается.
      File.WriteAllLines(
        Path.Combine(workspace, "attempts.log"),
        attempts.Select(attempt => $"{attempt.Name}: {attempt.Error ?? "ok"}").Prepend("exe: " + executable));
      string detail = installError ??
        attempts.Select(attempt => attempt.Error).LastOrDefault(error => !string.IsNullOrWhiteSpace(error)) ??
        string.Empty;
      throw new InvalidOperationException(Explain(detail) +
        " Подробности попыток: " + Path.Combine(workspace, "attempts.log"));
    }

    return Parse(File.ReadAllText(file));
  }

  /// <summary>Алиас winget из WindowsApps; если его нет — просто имя из PATH.</summary>
  private static string LaunchTarget()
  {
    string alias = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
      @"Microsoft\WindowsApps\winget.exe");
    return Exists(alias) ? alias : "winget";
  }

  /// <summary>Проверка, запускается ли winget вообще: попадает в лог попыток.</summary>
  private static string? TryVersion(string executable)
  {
    try
    {
      using Process process = Start(executable, "--version", shell: false, hidden: true);
      process.WaitForExit(30_000);
      return process.HasExited ? "код " + process.ExitCode : "не завершился";
    }
    catch (Exception exception)
    {
      return exception.GetType().Name + ": " + exception.Message;
    }
  }

  /// <summary>
  /// Папка для файла экспорта. Держим её рядом с данными приложения, а не во
  /// временной: файл остаётся, его видно в интерфейсе и можно прислать в поддержку.
  /// </summary>
  private static string ExportFolder()
  {
    foreach (string candidate in new[]
    {
      Path.Combine(AppContext.BaseDirectory, "export"),
      Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Autowinstapp",
        "export")
    })
    {
      try
      {
        Directory.CreateDirectory(candidate);
        return candidate;
      }
      catch (Exception)
      {
        // Пробуем следующее место.
      }
    }

    return TempWorkspace.Create("winget-");
  }

  /// <summary>Понятный текст вместо кода возврата winget.</summary>
  private static string Explain(string? error)
  {
    if (string.IsNullOrWhiteSpace(error))
    {
      return "winget не вернул список программ.";
    }

    if (error.Contains("Add-AppxPackage", StringComparison.OrdinalIgnoreCase) ||
        error.Contains("0x80073", StringComparison.OrdinalIgnoreCase) ||
        error.Contains("Appx", StringComparison.OrdinalIgnoreCase))
    {
      return "Не удалось установить winget: " + error;
    }

    if (error.Contains("-1978335231", StringComparison.Ordinal) ||
        error.Contains("0x8A150001", StringComparison.OrdinalIgnoreCase))
    {
      return "winget не запустился (0x8A150001). Проверьте в PowerShell команду “winget --version”; " +
        "если она не работает, переустановите App Installer из Microsoft Store.";
    }

    return error;
  }

  /// <summary>Разбирает файл <c>winget export</c>. Вынесено отдельно для проверки.</summary>
  public static IReadOnlyList<WingetPackage> Parse(string json, bool requireWingetSource = false)
  {
    using JsonDocument document = JsonDocument.Parse(json);
    if (!document.RootElement.TryGetProperty("Sources", out JsonElement sources))
    {
      return [];
    }

    var packages = new List<WingetPackage>();
    foreach (JsonElement source in sources.EnumerateArray())
    {
      string name = "winget";
      if (source.TryGetProperty("SourceDetails", out JsonElement details) &&
          details.TryGetProperty("Name", out JsonElement sourceName) &&
          sourceName.GetString() is { Length: > 0 } value)
      {
        name = value;
      }

      if (!source.TryGetProperty("Packages", out JsonElement list))
      {
        continue;
      }

      foreach (JsonElement package in list.EnumerateArray())
      {
        if (!package.TryGetProperty("PackageIdentifier", out JsonElement idElement) ||
            idElement.GetString() is not { Length: > 0 } id)
        {
          continue;
        }

        string version = package.TryGetProperty("Version", out JsonElement versionElement)
          ? versionElement.GetString() ?? string.Empty
          : string.Empty;
        packages.Add(new WingetPackage(id, version, name));
      }
    }

    return packages;
  }

  public static string? FindExecutable()
  {
    string? packaged = FindPackagedExecutable();
    if (packaged is not null)
    {
      return packaged;
    }

    string? path = Environment.GetEnvironmentVariable("PATH");
    foreach (string folder in (path ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
    {
      string candidate = Path.Combine(folder.Trim('"'), "winget.exe");
      if (Exists(candidate))
      {
        return candidate;
      }
    }

    string alias = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
      @"Microsoft\WindowsApps\winget.exe");
    return Exists(alias) ? alias : null;
  }

  /// <summary>Путь установки пакета App Installer из реестра (значение PackageRootFolder).</summary>
  private static string? FindPackagedExecutable()
  {
    try
    {
      using RegistryKey? repository = Registry.ClassesRoot.OpenSubKey(
        @"Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
      if (repository is null)
      {
        return null;
      }

      string[] names = repository.GetSubKeyNames()
        .Where(name => name.StartsWith(PackagePrefix, StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(name => name, StringComparer.OrdinalIgnoreCase)
        .ToArray();
      foreach (string name in names)
      {
        using RegistryKey? package = repository.OpenSubKey(name);
        if (package?.GetValue("PackageRootFolder") is not string folder || folder.Length == 0)
        {
          continue;
        }

        string candidate = Path.Combine(folder, "winget.exe");
        if (Exists(candidate))
        {
          return candidate;
        }
      }
    }
    catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException)
    {
    }

    return null;
  }

  /// <summary>Версия из реестра пакета: не зависит от запуска winget.</summary>
  private static string? FindPackageVersion()
  {
    try
    {
      using RegistryKey? repository = Registry.ClassesRoot.OpenSubKey(
        @"Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
      if (repository is null)
      {
        return null;
      }

      foreach (string name in repository.GetSubKeyNames())
      {
        if (!name.StartsWith(PackagePrefix, StringComparison.OrdinalIgnoreCase))
        {
          continue;
        }

        string[] parts = name.Split('_');
        return parts.Length > 1 ? parts[1] : null;
      }
    }
    catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException)
    {
    }

    return null;
  }

  private static string? TryExport(string executable, string arguments, string file, DateTime deadline)
  {
    var errors = new List<string>();
    foreach ((string name, bool shell, bool hidden) in new[]
    {
      ("через оболочку", true, true),
      ("с консолью", false, false),
      ("напрямую", false, true)
    })
    {
      if (DateTime.UtcNow >= deadline)
      {
        errors.Add(name + ": пропущено, время вышло");
        continue;
      }

      try
      {
        using Process process = Start(executable, arguments, shell, hidden);
        process.WaitForExit(2_000);
        DateTime stop = DateTime.UtcNow.AddSeconds(12);
        if (stop > deadline)
        {
          stop = deadline;
        }

        while (DateTime.UtcNow < stop)
        {
          if (File.Exists(file) && new FileInfo(file).Length > 0)
          {
            return null;
          }

          Thread.Sleep(500);
        }

        errors.Add(name + (process.HasExited
          ? ": файла нет (код " + process.ExitCode + ")"
          : ": файла нет"));
      }
      catch (Exception exception)
      {
        errors.Add(name + ": " + exception.GetType().Name + ": " + exception.Message);
      }
    }

    return string.Join("; ", errors);
  }

  /// <summary>
  /// Запуск winget. Потоки вывода не перенаправляются: через алиас winget с
  /// перенаправлением не активируется вовсе. Собственная консоль (hidden: false)
  /// нужна там, где пакет активируется только при наличии консоли.
  /// </summary>
  private static Process Start(string executable, string arguments, bool shell, bool hidden)
  {
    var startInfo = new ProcessStartInfo(executable, arguments)
    {
      UseShellExecute = shell,
      CreateNoWindow = hidden,
      WindowStyle = ProcessWindowStyle.Hidden,
      WorkingDirectory = Path.GetTempPath()
    };

    return Process.Start(startInfo)
      ?? throw new InvalidOperationException("Не удалось запустить winget.");
  }

  private static bool Exists(string path)
  {
    try
    {
      return File.Exists(path);
    }
    catch (Exception)
    {
      return false;
    }
  }
}


