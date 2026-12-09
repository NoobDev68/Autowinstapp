using System.Diagnostics;
using System.Net.Http;
using System.Windows.Forms;
using AutoInstall.Core;
using Microsoft.Win32;

namespace AutoInstall.Web;

/// <summary>
/// Locates oscdimg.exe and, when it is missing, installs the Deployment Tools
/// component of the Windows ADK into the application folder.
/// </summary>
public static class OscdimgSetup
{
  private const string AdkSetupUrl = "https://go.microsoft.com/fwlink/?linkid=2289980";
  private const string AdkInfoUrl = "https://learn.microsoft.com/windows-hardware/get-started/adk-install";
  private const string LocalOscdimgPath =
    "ADK/Assessment and Deployment Kit/Deployment Tools/amd64/Oscdimg/oscdimg.exe";

  /// <summary>
  /// Folder that receives the Deployment Tools component. It lives outside the
  /// portable folder so that moving the folder does not leave a stale ADK
  /// registration behind.
  /// </summary>
  private static string InstallFolder => Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "Autowinstapp",
    "ADK");

  /// <summary>
  /// Deployment Tools installed under the previous application name.
  /// </summary>
  private static string LegacyInstallFolder => Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "AutoInstall",
    "ADK");

  /// <summary>
  /// Returns the path of an available oscdimg.exe or null when it is not installed.
  /// </summary>
  public static string? Find()
  {
    return Candidates().FirstOrDefault(File.Exists);
  }

  /// <summary>
  /// Ensures oscdimg.exe is available, offering to install the Windows ADK
  /// Deployment Tools when it is missing. Returns null when the user declines
  /// or the installation fails.
  /// </summary>
  public static string? Ensure(IWin32Window? owner)
  {
    string? found = Find();
    if (found is not null)
    {
      return found;
    }

    DialogResult answer = MessageBox.Show(
      owner,
      "Для встраивания файла ответов в ISO нужен инструмент oscdimg.exe из состава Windows ADK.\n\n" +
      "Скачать и установить компонент Deployment Tools (около 100 МБ)?\n" +
      "Права администратора не нужны: компонент ставится в папку пользователя.\n\n" +
      "Можно и без установки: положите oscdimg.exe рядом с Autowinstapp.exe.",
      "Autowinstapp — сборка ISO",
      MessageBoxButtons.YesNo,
      MessageBoxIcon.Question,
      MessageBoxDefaultButton.Button1);

    if (answer != DialogResult.Yes)
    {
      MessageBox.Show(
        owner,
        "Без oscdimg.exe собрать образ нельзя.\n\n" +
        "Компонент можно установить позже кнопкой «Вшить в ISO…» или вручную:\n" + AdkInfoUrl,
        "Autowinstapp",
        MessageBoxButtons.OK,
        MessageBoxIcon.Information);
      return null;
    }

    Exception? failure = null;
    using (var progress = new ProgressForm(
      "Autowinstapp — установка компонента",
      "Загрузка Windows ADK",
      "Не закрывайте окно. Загрузка и установка занимают несколько минут."))
    {
      progress.Shown += async (_, _) =>
      {
        try
        {
          await InstallDeploymentToolsAsync(progress.Progress, progress.Token);
        }
        catch (OperationCanceledException)
        {
          failure = new OperationCanceledException("Установка отменена.");
        }
        catch (Exception exception)
        {
          failure = exception;
        }
        finally
        {
          progress.Finish();
        }
      };
      progress.ShowDialog(owner);
    }

    found = Find();
    if (found is not null)
    {
      return found;
    }

    string details = failure?.Message ?? "Компонент не обнаружен после установки.";
    MessageBox.Show(
      owner,
      "Не удалось установить Windows ADK Deployment Tools.\n\n" +
      details + "\n\n" +
      "Можно установить компонент вручную:\n" + AdkInfoUrl +
      "\n\nИли положить oscdimg.exe рядом с Autowinstapp.exe.",
      "Autowinstapp",
      MessageBoxButtons.OK,
      MessageBoxIcon.Error);
    return null;
  }

  private static async Task InstallDeploymentToolsAsync(
    IProgress<WorkProgress> progress,
    CancellationToken cancellationToken)
  {
    string folder = TempWorkspace.Create("adk-");
    string setupPath = Path.Combine(folder, "adksetup.exe");

    try
    {
      progress.Report(new WorkProgress("Скачивание установщика ADK…", null));
      using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
      using HttpResponseMessage response = await http.GetAsync(
        AdkSetupUrl,
        HttpCompletionOption.ResponseHeadersRead,
        cancellationToken);
      response.EnsureSuccessStatusCode();

      if (response.Content.Headers.ContentType?.MediaType is "text/html")
      {
        throw new InvalidOperationException("Сервер загрузки вернул веб-страницу вместо установщика.");
      }

      long? total = response.Content.Headers.ContentLength;
      await using (Stream source = await response.Content.ReadAsStreamAsync(cancellationToken))
      await using (FileStream target = File.Create(setupPath))
      {
        byte[] buffer = new byte[81920];
        long received = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
          await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
          received += read;
          if (total is > 0)
          {
            int percent = (int)Math.Clamp(received * 100 / total.Value, 0, 100);
            progress.Report(new WorkProgress($"Скачивание установщика ADK… {percent}%", percent));
          }
        }
      }

      cancellationToken.ThrowIfCancellationRequested();
      if (new FileInfo(setupPath).Length < 100_000)
      {
        throw new InvalidOperationException("Скачанный установщик имеет подозрительно маленький размер.");
      }

      string installPath = InstallFolder;
      Directory.CreateDirectory(installPath);
      progress.Report(new WorkProgress("Установка ADK Deployment Tools…", null));

      var startInfo = new ProcessStartInfo(setupPath)
      {
        UseShellExecute = true,
        Arguments =
          $"/quiet /installpath \"{installPath}\" /features OptionId.DeploymentTools /norestart /ceip off",
        WorkingDirectory = folder
      };
      using Process process = Process.Start(startInfo)
        ?? throw new InvalidOperationException("Не удалось запустить установщик ADK.");
      await process.WaitForExitAsync(cancellationToken);
      cancellationToken.ThrowIfCancellationRequested();

      progress.Report(new WorkProgress("Проверка установки…", null));
      if (process.ExitCode == 1001)
      {
        throw new InvalidOperationException(
          "Windows ADK уже зарегистрирован в системе, но его файлы не найдены. " +
          "Удалите прежнюю установку командой adksetup.exe /uninstall или положите oscdimg.exe рядом с Autowinstapp.exe.");
      }
      if (process.ExitCode is not (0 or 3010))
      {
        throw new InvalidOperationException($"Установщик ADK завершился с кодом {process.ExitCode}.");
      }

      for (int attempt = 0; attempt < 60; attempt++)
      {
        if (Find() is not null)
        {
          return;
        }
        await Task.Delay(1000, cancellationToken);
      }

      throw new InvalidOperationException("oscdimg.exe не появился после установки ADK.");
    }
    finally
    {
      try
      {
        if (Directory.Exists(folder))
        {
          Directory.Delete(folder, recursive: true);
        }
      }
      catch
      {
        // The temporary folder can be cleaned up by the OS later.
      }
    }
  }

  private static IEnumerable<string> Candidates()
  {
    yield return Path.Combine(AppContext.BaseDirectory, "oscdimg.exe");
    yield return Path.Combine(AppContext.BaseDirectory, LocalOscdimgPath);
    yield return Path.Combine(InstallFolder, "Assessment and Deployment Kit", "Deployment Tools", "amd64", "Oscdimg", "oscdimg.exe");
    yield return Path.Combine(InstallFolder, "Assessment and Deployment Kit", "Deployment Tools", "x86", "Oscdimg", "oscdimg.exe");
    yield return Path.Combine(LegacyInstallFolder, "Assessment and Deployment Kit", "Deployment Tools", "amd64", "Oscdimg", "oscdimg.exe");
    yield return Path.Combine(LegacyInstallFolder, "Assessment and Deployment Kit", "Deployment Tools", "x86", "Oscdimg", "oscdimg.exe");

    foreach (string kitsRoot in KitsRoots())
    {
      foreach (string architecture in new[] { "amd64", "x86" })
      {
        yield return Path.Combine(
          kitsRoot,
          "Assessment and Deployment Kit",
          "Deployment Tools",
          architecture,
          "Oscdimg",
          "oscdimg.exe");
      }
    }

    foreach (string programFiles in new[]
    {
      Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
      Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
    })
    {
      if (string.IsNullOrEmpty(programFiles))
      {
        continue;
      }
      foreach (string architecture in new[] { "amd64", "x86" })
      {
        yield return Path.Combine(
          programFiles,
          "Windows Kits",
          "10",
          "Assessment and Deployment Kit",
          "Deployment Tools",
          architecture,
          "Oscdimg",
          "oscdimg.exe");
      }
    }

    string? path = Environment.GetEnvironmentVariable("PATH");
    if (!string.IsNullOrWhiteSpace(path))
    {
      foreach (string folder in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
      {
        yield return Path.Combine(folder, "oscdimg.exe");
      }
    }
  }

  private static IEnumerable<string> KitsRoots()
  {
    (RegistryHive Hive, RegistryView View)[] locations =
    [
      (RegistryHive.LocalMachine, RegistryView.Registry32),
      (RegistryHive.LocalMachine, RegistryView.Registry64),
      (RegistryHive.CurrentUser, RegistryView.Registry64),
      (RegistryHive.CurrentUser, RegistryView.Registry32)
    ];

    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach ((RegistryHive hive, RegistryView view) in locations)
    {
      string? root = null;
      try
      {
        using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view);
        using RegistryKey? kits = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows Kits\Installed Roots");
        root = kits?.GetValue("KitsRoot10") as string;
      }
      catch
      {
        // Missing or unreadable registry keys just mean this location is unknown.
      }
      if (!string.IsNullOrWhiteSpace(root) && Directory.Exists(root) && seen.Add(root))
      {
        yield return root;
      }
    }
  }
}
