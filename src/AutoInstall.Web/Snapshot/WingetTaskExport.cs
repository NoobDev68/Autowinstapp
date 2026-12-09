using System.Diagnostics;
using System.IO;

namespace AutoInstall.Web.Snapshot;

/// <summary>
/// Экспорт списка программ через задачу планировщика, зарегистрированную из
/// PowerShell.
///
/// Запуск winget из процесса приложения на части систем не срабатывает: пакет
/// App Installer не активируется, и winget завершается с 0x8A150001, не начав
/// работу. Задача планировщика запускает winget в сессии службы, где активация
/// проходит. Задача одноразовая и удаляется сразу после экспорта.
/// </summary>
internal static class WingetTaskExport
{
  private const string TaskName = "AutowinstappWingetExport";

  /// <summary>Возвращает null при успехе или текст ошибки.</summary>
  public static string? Run(string file, string log)
  {
    string folder = Path.GetDirectoryName(file)!;
    string script = Path.Combine(folder, "scan-apps.ps1");

    try
    {
      // Скрипт пишем с BOM: PowerShell 5.1 иначе читает его как ANSI.
      File.WriteAllText(
        script,
        "$ErrorActionPreference = 'Stop'\r\n" +
        "$name = '" + TaskName + "'\r\n" +
        "$action = New-ScheduledTaskAction -Execute 'cmd.exe' -Argument '/c winget export -o \"" + file +
        "\" --include-versions --accept-source-agreements --disable-interactivity > \"" + log + "\" 2>&1'\r\n" +
        "$principal = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Highest\r\n" +
        "Register-ScheduledTask -TaskName $name -Action $action -Principal $principal -Force | Out-Null\r\n" +
        "Start-ScheduledTask -TaskName $name\r\n" +
        "for ($i = 0; $i -lt 40; $i++) {\r\n" +
        "  Start-Sleep -Seconds 2\r\n" +
        "  if ((Test-Path -LiteralPath '" + file + "') -and ((Get-Item -LiteralPath '" + file + "').Length -gt 0)) { break }\r\n" +
        "}\r\n" +
        "Unregister-ScheduledTask -TaskName $name -Confirm:$false -ErrorAction SilentlyContinue\r\n",
        new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

      var startInfo = new ProcessStartInfo(
        "powershell.exe",
        "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\"")
      {
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true
      };

      using Process process = Process.Start(startInfo)
        ?? throw new InvalidOperationException("не удалось запустить PowerShell");
      Task<string> error = process.StandardError.ReadToEndAsync();
      Task<string> output = process.StandardOutput.ReadToEndAsync();
      process.WaitForExit(120_000);
      string detail = (error.GetAwaiter().GetResult() + " " + output.GetAwaiter().GetResult()).Trim();

      if (File.Exists(file) && new FileInfo(file).Length > 0)
      {
        return null;
      }

      return string.IsNullOrWhiteSpace(detail) ? "задача не создала файл" : detail[^Math.Min(400, detail.Length)..];
    }
    catch (Exception exception)
    {
      return exception.GetType().Name + ": " + exception.Message;
    }
    finally
    {
      try
      {
        File.Delete(script);
      }
      catch (Exception)
      {
        // Файл мог остаться, если его ещё читает система.
      }
    }
  }
}
