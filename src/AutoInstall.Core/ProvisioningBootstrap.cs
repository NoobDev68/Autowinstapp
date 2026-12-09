namespace AutoInstall.Core;

/// <summary>
/// Скрипт, который на этапе specialize переносит полезную нагрузку с установочного
/// носителя в систему и регистрирует задачу первого входа.
///
/// Это нужно потому, что папку <c>$OEM$</c> копирует только setup.exe. Если
/// разметка и установка идут через собственный PE-скрипт (PEMode=Generated),
/// <c>$OEM$</c> остаётся на носителе, и без этого шага сценарий первого входа
/// никогда не запустится.
/// </summary>
public static class ProvisioningBootstrap
{
  public const string Destination = @"C:\Windows\Setup\Autowinstapp";

  public const string Script = """
    @echo off
    setlocal
    set "DEST=C:\Windows\Setup\Autowinstapp"
    if exist "%DEST%\provision.ps1" goto schedule
    for %%d in (D E F G H I J K L M N) do (
      if exist "%%d:\sources\$OEM$\$$\Setup\Autowinstapp\provision.ps1" (
        xcopy /E /I /Y /H "%%d:\sources\$OEM$\$$\Setup\Autowinstapp" "%DEST%" >nul
        goto schedule
      )
      if exist "%%d:\Autowinstapp\provision.ps1" (
        xcopy /E /I /Y /H "%%d:\Autowinstapp" "%DEST%" >nul
        goto schedule
      )
    )
    exit /b 0
    :schedule
    if exist "%DEST%\schedule.ps1" powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%DEST%\schedule.ps1"
    exit /b 0
    """;

  /// <summary>
  /// Резервный запуск на первом входе: сценарий стартует отдельным процессом,
  /// поэтому не блокирует вход и не зависит от регистрации задачи.
  /// </summary>
  public const string FirstLogonScript = """
    @echo off
    if not exist "C:\Windows\Setup\Autowinstapp\provision.ps1" exit /b 0
    start "" /b powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "C:\Windows\Setup\Autowinstapp\provision.ps1"
    exit /b 0
    """;
}
