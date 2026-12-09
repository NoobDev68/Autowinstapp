using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using AutoInstall.Core;

namespace AutoInstall.Web.Snapshot;

/// <summary>Результат выгрузки драйверов в пакет.</summary>
public sealed record DriverExportResult(bool Ok, string? Error, int Exported, bool Cancelled);

/// <summary>
/// Выгружает INF-пакеты драйверов в папку пакета. <c>pnputil /export-driver</c>
/// требует прав администратора, поэтому сценарий запускается с повышением и
/// одним запросом UAC на весь набор.
/// </summary>
public static class DriverExporter
{
  private const string Script = """
    $ErrorActionPreference = 'Stop'
    $destination = '__DEST__'
    New-Item -ItemType Directory -Force -Path $destination | Out-Null
    $log = @()
    foreach ($item in (Get-Content -LiteralPath '__LIST__' -Encoding UTF8)) {
      $name = $item.Trim()
      if (-not $name) { continue }
      $out = & pnputil.exe /export-driver $name $destination 2>&1
      $log += "$name | $LASTEXITCODE | $($out -join ' ')"
    }
    $log | Out-File -LiteralPath '__LOG__' -Encoding UTF8
    """;

  public static DriverExportResult Export(IReadOnlyList<string> infNames, string destination)
  {
    if (infNames.Count == 0)
    {
      return new DriverExportResult(true, null, 0, false);
    }

    string workspace = TempWorkspace.Create("drv-export-");
    try
    {
      string listFile = Path.Combine(workspace, "list.txt");
      string logFile = Path.Combine(workspace, "export.log");
      string scriptFile = Path.Combine(workspace, "export.ps1");

      File.WriteAllLines(listFile, infNames, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
      Directory.CreateDirectory(destination);
      File.WriteAllText(
        scriptFile,
        Script
          .Replace("__DEST__", Quote(destination))
          .Replace("__LIST__", Quote(listFile))
          .Replace("__LOG__", Quote(logFile)),
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

      string shell = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.System),
        @"WindowsPowerShell\v1.0\powershell.exe");

      var startInfo = new ProcessStartInfo(shell, $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptFile}\"")
      {
        UseShellExecute = true,
        Verb = "runas",
        WindowStyle = ProcessWindowStyle.Hidden
      };

      using Process process = Process.Start(startInfo)
        ?? throw new InvalidOperationException("Не удалось запустить экспорт драйверов.");

      if (!process.WaitForExit(TimeSpan.FromMinutes(10)))
      {
        try
        {
          process.Kill(entireProcessTree: true);
        }
        catch (Exception)
        {
          // Процесс уже завершился.
        }
        return new DriverExportResult(false, "Экспорт драйверов не завершился за 10 минут.", 0, false);
      }

      int exported = Directory.EnumerateFiles(destination, "*.inf", SearchOption.AllDirectories).Count();
      if (exported > 0)
      {
        return new DriverExportResult(true, null, exported, false);
      }

      string detail = File.Exists(logFile) ? File.ReadAllText(logFile).Trim() : string.Empty;
      return new DriverExportResult(false,
        string.IsNullOrWhiteSpace(detail)
          ? "pnputil не выгрузил ни одного драйвера."
          : detail, 0, false);
    }
    catch (Win32Exception exception) when (exception.NativeErrorCode == 1223)
    {
      return new DriverExportResult(false, "Экспорт драйверов отменён.", 0, true);
    }
    catch (Exception exception)
    {
      return new DriverExportResult(false, exception.Message, 0, false);
    }
    finally
    {
      TempWorkspace.TryDelete(workspace);
    }
  }

  private static string Quote(string path) => path.Replace("'", "''");
}
