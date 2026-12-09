using System.Text;

namespace AutoInstall.Web.Snapshot;

/// <summary>
/// Собирает переносимый набор: копию пакета, сценарий первого входа и
/// <c>RunRestore.cmd</c>, которым набор запускается на другой машине.
/// </summary>
public static class BundleBuilder
{
  public const string LauncherName = "RunRestore.cmd";

  public static string Build(string packagePath, string targetFolder, string name)
  {
    PackageChecker.EnsureUsable(packagePath);

    if (string.IsNullOrWhiteSpace(targetFolder) || !Directory.Exists(targetFolder))
    {
      throw new PackageException("Не выбрана папка для набора.");
    }

    string root = Path.Combine(targetFolder, SnapshotStore.SanitizeName(name) + "-restore");
    if (Directory.Exists(root))
    {
      Directory.Delete(root, recursive: true);
    }

    Directory.CreateDirectory(root);
    CopyTree(packagePath, root);

    WriteText(Path.Combine(root, "provision.ps1"), PayloadBuilder.ProvisionScript, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    WriteText(Path.Combine(root, LauncherName), Launcher, new ASCIIEncoding());
    WriteText(Path.Combine(root, "README.txt"), Readme(name), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    return root;
  }

  private static void WriteText(string path, string text, Encoding encoding)
  {
    File.WriteAllText(path, text.Replace("\r\n", "\n").Replace("\n", "\r\n"), encoding);
  }

  private static void CopyTree(string source, string target)
  {
    foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
    {
      string relative = Path.GetRelativePath(source, file);
      string destination = Path.Combine(target, relative);
      Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
      File.Copy(file, destination, overwrite: true);
    }
  }

  private const string Launcher = """
    @echo off
    setlocal
    if /i "%~1"=="/check" (
      powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0provision.ps1" -Check
      echo.
      pause
      exit /b
    )
    if /i "%~1"=="/simulate" (
      powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0provision.ps1" -Simulate
      echo.
      pause
      exit /b
    )
    net session >nul 2>&1
    if errorlevel 1 (
      powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
      exit /b
    )
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0provision.ps1"
    echo.
    pause
    """;

  private static string Readme(string name) => $"""
    Набор «{name}» для переноса на другую машину.

    1. Скопируйте эту папку на целевой компьютер.
    2. Запустите RunRestore.cmd и подтвердите запрос прав администратора.
    3. Проверить набор без изменений: RunRestore.cmd /check
    4. Посмотреть план без изменений: RunRestore.cmd /simulate
    5. Прогресс и отчёт: %ProgramData%\Autowinstapp\logs и report.txt

    Что будет сделано: установка программ из winget, драйверы, данные программ
    в профиль пользователя, параметры Windows. Нужен интернет для программ;
    при отсутствии winget будет установлен App Installer.
    """;
}
