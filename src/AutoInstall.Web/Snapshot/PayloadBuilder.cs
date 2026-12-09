using System.Text;

namespace AutoInstall.Web.Snapshot;

/// <summary>
/// Собирает полезную нагрузку для установочного носителя: копию пакета,
/// скрипт первого входа и регистрацию задачи. Всё это раскладывается в
/// структуру <c>$OEM$</c>, которую установщик Windows копирует сам:
/// <c>$$\Setup\Autowinstapp</c> → <c>C:\Windows\Setup\Autowinstapp</c>.
/// </summary>
public static class PayloadBuilder
{
  public const string PayloadFolder = "Autowinstapp";
  public const string ScriptsFolder = "Scripts";
  public const string SetupCompleteName = "SetupComplete.cmd";

  public static string Build(string packagePath, string workRoot)
  {
    PackageChecker.EnsureUsable(packagePath);

    string root = Path.Combine(workRoot, "payload");
    string payload = Path.Combine(root, PayloadFolder);
    Directory.CreateDirectory(payload);
    CopyDirectory(packagePath, payload);

    File.WriteAllText(
      Path.Combine(payload, "provision.ps1"),
      ProvisionScript,
      new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    File.WriteAllText(
      Path.Combine(payload, "schedule.ps1"),
      ScheduleScript,
      new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

    string scripts = Path.Combine(root, ScriptsFolder);
    Directory.CreateDirectory(scripts);
    File.WriteAllText(
      Path.Combine(scripts, SetupCompleteName),
      SetupCompleteScript,
      new ASCIIEncoding());

    return root;
  }

  private static void CopyDirectory(string source, string target)
  {
    foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
    {
      string relative = Path.GetRelativePath(source, file);
      string destination = Path.Combine(target, relative);
      Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
      File.Copy(file, destination, overwrite: true);
    }
  }

  private const string SetupCompleteScript = """
    @echo off
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "C:\Windows\Setup\Autowinstapp\schedule.ps1" >> "C:\Windows\Setup\Autowinstapp\setup.log" 2>&1
    """;

  // Задача регистрируется из XML: группу Users задаём SID-ом, потому что на
  // русской Windows имя BUILTIN\Users не резолвится (Register-ScheduledTask
  // падает с 0x80070534).
  private const string ScheduleScript = """
    $ErrorActionPreference = 'Stop'
    $shell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $script = 'C:\Windows\Setup\Autowinstapp\provision.ps1'
    $task = @"
    <?xml version="1.0" encoding="UTF-16"?>
    <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
      <RegistrationInfo>
        <Description>Autowinstapp: apply snapshot at first logon</Description>
      </RegistrationInfo>
      <Triggers>
        <LogonTrigger>
          <Enabled>true</Enabled>
        </LogonTrigger>
      </Triggers>
      <Principals>
        <Principal id="Author">
          <GroupId>S-1-5-32-545</GroupId>
          <RunLevel>HighestAvailable</RunLevel>
        </Principal>
      </Principals>
      <Settings>
        <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
        <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
        <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
        <AllowHardTerminate>true</AllowHardTerminate>
        <StartWhenAvailable>true</StartWhenAvailable>
        <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
        <AllowStartOnDemand>true</AllowStartOnDemand>
        <Enabled>true</Enabled>
        <Hidden>false</Hidden>
        <RunOnlyIfIdle>false</RunOnlyIfIdle>
        <WakeToRun>false</WakeToRun>
        <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
        <Priority>7</Priority>
        <RestartOnFailure>
          <Interval>PT5M</Interval>
          <Count>3</Count>
        </RestartOnFailure>
      </Settings>
      <Actions Context="Author">
        <Exec>
          <Command>$shell</Command>
          <Arguments>-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "$script"</Arguments>
        </Exec>
      </Actions>
    </Task>
    "@
    $log = 'C:\Windows\Setup\Autowinstapp\schedule.log'
    try {
      Register-ScheduledTask -TaskName 'AutowinstappProvision' -Xml $task -Force | Out-Null
      'schedule: ok' | Out-File -FilePath $log -Encoding UTF8
    } catch {
      ('schedule: ' + $_.Exception.Message) | Out-File -FilePath $log -Encoding UTF8
    }
    """;

  public const string ProvisionScript = """
    param([switch]$Check, [switch]$Simulate)
    # Autowinstapp: первый вход. Ставит программы, драйверы, данные и настройки из снимка.
    $ErrorActionPreference = 'Continue'
    $ProgressPreference = 'SilentlyContinue'
    $root = Split-Path -Parent $MyInvocation.MyCommand.Path

    if ($Check) {
      $problems = 0
      Write-Host ''
      Write-Host ('Проверка набора: ' + $root)
      $manifestPath = Join-Path $root 'manifest.json'
      if (-not (Test-Path -LiteralPath $manifestPath)) {
        Write-Host '  ОШИБКА: нет manifest.json'
        exit 1
      }
      $manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
      Write-Host ('  источник: {0}, Windows {1}' -f $manifest.machine, $manifest.windows)
      Write-Host ('  программ в манифесте: ' + $manifest.apps.Count)
      Write-Host ('  драйверов в манифесте: ' + $manifest.drivers.Count)
      if ($manifest.settings) { Write-Host ('  параметров: ' + $manifest.settings.Count) }

      $winget = Join-Path $root 'apps\winget.json'
      if ($manifest.apps.Count -gt 0 -and -not (Test-Path -LiteralPath $winget)) {
        Write-Host '  ОШИБКА: нет apps\winget.json'
        $problems++
      }
      $drivers = Join-Path $root 'drivers'
      if ($manifest.drivers.Count -gt 0) {
        $inf = @(Get-ChildItem -LiteralPath $drivers -Recurse -Filter *.inf -ErrorAction SilentlyContinue)
        if ($inf.Count -eq 0) { Write-Host '  ПРЕДУПРЕЖДЕНИЕ: файлы драйверов не выгружены' }
        else { Write-Host ('  пакетов драйверов: ' + $inf.Count) }
      }
      $data = Join-Path $root 'data'
      if (Test-Path -LiteralPath $data) {
        Write-Host ('  папок данных: ' + @(Get-ChildItem -LiteralPath $data -Recurse -Directory).Count)
      }
      $settings = Join-Path $root 'settings\settings.json'
      if (Test-Path -LiteralPath $settings) {
        $settingItems = Get-Content -LiteralPath $settings -Raw -Encoding UTF8 | ConvertFrom-Json
        Write-Host ('  параметров в settings.json: ' + @($settingItems).Count)
      }
      if ((Get-Command winget.exe -ErrorAction SilentlyContinue)) { Write-Host '  winget: найден' }
      else { Write-Host '  winget: не найден — будет установлен при запуске' }
      Write-Host ''
      if ($problems -gt 0) { Write-Host ('Ошибок: ' + $problems); exit $problems }
      Write-Host 'Набор готов к применению.'
      exit 0
    }

    if ($Simulate) {
      Write-Host ''
      Write-Host ('Симуляция: ' + $root)
      $appsFile = Join-Path $root 'apps\winget.json'
      if (Test-Path -LiteralPath $appsFile) {
        $sources = (Get-Content -LiteralPath $appsFile -Raw -Encoding UTF8 | ConvertFrom-Json).Sources
        $count = 0
        foreach ($source in $sources) { $count += @($source.Packages).Count }
        Write-Host ('  winget import: программ ' + $count)
      }
      $driversDir = Join-Path $root 'drivers'
      if (Test-Path -LiteralPath $driversDir) {
        $inf = @(Get-ChildItem -LiteralPath $driversDir -Recurse -Filter *.inf -ErrorAction SilentlyContinue)
        Write-Host ('  pnputil: пакетов ' + $inf.Count)
        foreach ($item in ($inf | Select-Object -First 5)) { Write-Host ('    ' + $item.Name) }
      }
      $dataDir = Join-Path $root 'data'
      if (Test-Path -LiteralPath $dataDir) {
        foreach ($app in Get-ChildItem -LiteralPath $dataDir -Directory -ErrorAction SilentlyContinue) {
          foreach ($kind in Get-ChildItem -LiteralPath $app.FullName -Directory -ErrorAction SilentlyContinue) {
            $targetRoot = if ($kind.Name -eq 'roaming') { $env:APPDATA } else { $env:LOCALAPPDATA }
            foreach ($folder in Get-ChildItem -LiteralPath $kind.FullName -Directory -ErrorAction SilentlyContinue) {
              $files = @(Get-ChildItem -LiteralPath $folder.FullName -Recurse -File -ErrorAction SilentlyContinue)
              Write-Host ('  данные: ' + (Join-Path $targetRoot $folder.Name) + ' (' + $files.Count + ' файлов)')
            }
          }
        }
      }
      $settingsFile = Join-Path $root 'settings\settings.json'
      if (Test-Path -LiteralPath $settingsFile) {
        $settingItems = Get-Content -LiteralPath $settingsFile -Raw -Encoding UTF8 | ConvertFrom-Json
        foreach ($item in $settingItems) {
          $hive = if ($item.hive -eq 'HKLM') { 'HKLM' } else { 'HKCU' }
          Write-Host ('  настройка: ' + $hive + '\' + $item.key + '\' + $item.name + ' = ' + $item.value)
        }
      }
      Write-Host 'Симуляция завершена, изменений нет.'
      exit 0
    }

    # Первый вход запускает сценарий двумя путями (задача планировщика и
    # резервный скрипт фазы FirstLogon). Второй процесс должен молча выйти,
    # иначе он перезапишет отчёт уже завершённого прогона.
    $mutex = New-Object System.Threading.Mutex($false, 'Global\AutowinstappProvisioning')
    $acquired = $false
    try { $acquired = $mutex.WaitOne(0) } catch { $acquired = $true }
    if (-not $acquired) { exit 0 }

    $logs = Join-Path $env:ProgramData 'Autowinstapp\logs'
    New-Item -ItemType Directory -Force -Path $logs | Out-Null
    $log = Join-Path $logs ('provision-{0:yyyyMMdd-HHmmss}.log' -f (Get-Date))
    $report = Join-Path $env:ProgramData 'Autowinstapp\report.txt'
    $statePath = Join-Path $env:ProgramData 'Autowinstapp\state.json'
    $state = @{ completed = @() }
    if (Test-Path -LiteralPath $statePath) {
      try { $state = Get-Content -LiteralPath $statePath -Raw -Encoding UTF8 | ConvertFrom-Json } catch { }
    }
    function Save-State {
      $state | ConvertTo-Json -Depth 4 | Out-File -LiteralPath $statePath -Encoding UTF8
    }
    function Write-Log([string]$message) {
      $line = ('[{0:HH:mm:ss}] {1}' -f (Get-Date), $message)
      Add-Content -LiteralPath $log -Value $line -Encoding UTF8
      Add-Content -LiteralPath $report -Value $line -Encoding UTF8
      Write-Host $line
    }
    function Done([string]$phase) { return ($state.completed -contains $phase) }
    function Mark([string]$phase) { $state.completed += $phase; Save-State }

    # Отчёт обнуляется только на чистой системе: если state.json уже есть,
    # это повторный запуск после перезагрузки, и прошлые записи нужно сохранить.
    if (-not (Test-Path -LiteralPath $statePath)) {
      if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report -Force -ErrorAction SilentlyContinue }
    }
    Write-Log 'Autowinstapp: начало настройки'

    function Wait-Network {
      for ($i = 0; $i -lt 60; $i++) {
        try {
          $client = New-Object System.Net.Sockets.TcpClient
          $task = $client.ConnectAsync('cdn.winget.microsoft.com', 443)
          if ($task.Wait(3000) -and $client.Connected) { $client.Close(); return $true }
          $client.Close()
        } catch { }
        Start-Sleep -Seconds 10
      }
      return $false
    }

    function Ensure-Winget {
      $command = Get-Command winget.exe -ErrorAction SilentlyContinue
      if ($command) { return $command.Source }
      Write-Log 'winget не найден, устанавливаем App Installer'
      $folder = Join-Path $env:TEMP 'Autowinstapp-winget'
      New-Item -ItemType Directory -Force -Path $folder | Out-Null
      $bundle = Join-Path $folder 'AppInstaller.msixbundle'
      try {
        Invoke-WebRequest -Uri 'https://aka.ms/getwinget' -OutFile $bundle -UseBasicParsing
        Add-AppxPackage -Path $bundle -ErrorAction Stop
        $command = Get-Command winget.exe -ErrorAction SilentlyContinue
        if ($command) { return $command.Source }
        throw 'winget не появился после установки'
      } catch {
        Write-Log ('winget: первая попытка не удалась — ' + $_.Exception.Message + '; ставим зависимости')
      }

      # На «голой» Windows 10 бандлу не хватает VCLibs и WindowsAppRuntime:
      # берём архив зависимостей из релиза winget-cli и повторяем установку.
      try {
        $release = Invoke-RestMethod -Uri 'https://api.github.com/repos/microsoft/winget-cli/releases/latest' -UseBasicParsing -Headers @{ 'User-Agent' = 'Autowinstapp' }
        $asset = $release.assets | Where-Object { $_.name -like '*Dependencies.zip' } | Select-Object -First 1
        if ($asset) {
          $archive = Join-Path $folder 'dependencies.zip'
          Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $archive -UseBasicParsing
          $unpacked = Join-Path $folder 'dependencies'
          Expand-Archive -LiteralPath $archive -DestinationPath $unpacked -Force
          $packages = @(Get-ChildItem -LiteralPath $unpacked -Recurse -Filter *.appx |
            Where-Object { $_.Name -notlike '*arm*' })
          $x64 = @($packages | Where-Object { $_.Name -like '*_x64*' })
          if ($x64.Count -gt 0) { $packages = $x64 }
          foreach ($package in $packages) {
            & Add-AppxPackage -Path $package.FullName -ErrorAction SilentlyContinue
          }
          Add-AppxPackage -Path $bundle -ErrorAction Stop
          $command = Get-Command winget.exe -ErrorAction SilentlyContinue
          if ($command) { return $command.Source }
        }
      } catch {
        Write-Log ('winget: зависимости не помогли — ' + $_.Exception.Message)
      }
      return $null
    }

    if (-not (Done 'apps')) {
      if (-not (Wait-Network)) { Write-Log 'Нет сети: программы пропущены' }
      $winget = Ensure-Winget
      $list = Join-Path $root 'apps\winget.json'
      if ($winget -and (Test-Path -LiteralPath $list)) {
        Write-Log 'Установка программ из winget'
        & $winget import -i $list --accept-package-agreements --accept-source-agreements --ignore-unavailable --disable-interactivity
        Write-Log ('winget import: код ' + $LASTEXITCODE)
        # Импорт возвращает 0 и при пропущенных пакетах (битый манифест,
        # недоступный установщик), поэтому проверяем каждый пакет отдельно.
        try {
          $wanted = @()
          foreach ($source in (Get-Content -LiteralPath $list -Raw -Encoding UTF8 | ConvertFrom-Json).Sources) {
            foreach ($package in $source.Packages) { $wanted += $package.PackageIdentifier }
          }
          $missing = @()
          foreach ($id in $wanted) {
            $found = (& $winget list --id $id -e --accept-source-agreements --disable-interactivity 2>$null | Out-String)
            if ($found -match 'No installed package' -or $found.Trim().Length -eq 0) { $missing += $id }
          }
          Write-Log ('Программы: установлено ' + ($wanted.Count - $missing.Count) + ' из ' + $wanted.Count)
          foreach ($id in $missing) { Write-Log ('  не установлено: ' + $id) }
        } catch {
          Write-Log ('Проверка установки: ошибка — ' + $_.Exception.Message)
        }
        Mark 'apps'
      } else {
        Write-Log 'winget или список программ недоступны: шаг пропущен'
      }
    }

    if (-not (Done 'drivers')) {
      $drivers = Join-Path $root 'drivers'
      if (Test-Path -LiteralPath $drivers) {
        $inf = Get-ChildItem -LiteralPath $drivers -Recurse -Filter *.inf -ErrorAction SilentlyContinue
        Write-Log ('Драйверы: пакетов ' + $inf.Count)
        foreach ($item in $inf) {
          $out = & pnputil.exe /add-driver $item.FullName /install 2>&1
          Write-Log ('  ' + $item.Name + ': ' + ($out -join ' '))
        }
      }
      Mark 'drivers'
    }

    if (-not (Done 'data')) {
      $data = Join-Path $root 'data'
      if (Test-Path -LiteralPath $data) {
        foreach ($app in Get-ChildItem -LiteralPath $data -Directory -ErrorAction SilentlyContinue) {
          foreach ($kind in Get-ChildItem -LiteralPath $app.FullName -Directory -ErrorAction SilentlyContinue) {
            $targetRoot = if ($kind.Name -eq 'roaming') { $env:APPDATA } else { $env:LOCALAPPDATA }
            foreach ($folder in Get-ChildItem -LiteralPath $kind.FullName -Directory -ErrorAction SilentlyContinue) {
              $target = Join-Path $targetRoot $folder.Name
              New-Item -ItemType Directory -Force -Path $target | Out-Null
              $copied = 0
              foreach ($file in Get-ChildItem -LiteralPath $folder.FullName -Recurse -File -ErrorAction SilentlyContinue) {
                $relative = $file.FullName.Substring($folder.FullName.Length).TrimStart('\')
                $destination = Join-Path $target $relative
                New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
                Copy-Item -LiteralPath $file.FullName -Destination $destination -Force -ErrorAction SilentlyContinue
                $copied++
              }
              Write-Log ('Данные ' + $app.Name + ': ' + $folder.Name + ' — файлов ' + $copied)
            }
          }
        }
      }
      Mark 'data'
    }

    if (-not (Done 'settings')) {
      $file = Join-Path $root 'settings\settings.json'
      if (Test-Path -LiteralPath $file) {
        $items = Get-Content -LiteralPath $file -Raw -Encoding UTF8 | ConvertFrom-Json
        foreach ($item in $items) {
          try {
            $hive = if ($item.hive -eq 'HKLM') { 'HKLM:' } else { 'HKCU:' }
            $path = $hive + '\' + $item.key
            if (-not (Test-Path -LiteralPath $path)) { New-Item -Path $path -Force | Out-Null }
            if ($item.type -eq 'dword') {
              New-ItemProperty -LiteralPath $path -Name $item.name -Value ([int]$item.value) -PropertyType DWord -Force | Out-Null
            } else {
              New-ItemProperty -LiteralPath $path -Name $item.name -Value ([string]$item.value) -PropertyType String -Force | Out-Null
            }
            Write-Log ('Настройка: ' + $item.title + ' = ' + $item.display)
          } catch {
            Write-Log ('Настройка ' + $item.id + ': ошибка — ' + $_.Exception.Message)
          }
        }
      }
      Mark 'settings'
    }

    if (-not (Done 'wallpaper')) {
      $folder = Join-Path $root 'wallpaper'
      if (Test-Path -LiteralPath $folder) {
        $image = Get-ChildItem -LiteralPath $folder -File | Select-Object -First 1
        if ($image) {
          $style = '10'
          $tile = '0'
          try {
            $manifest = Get-Content -LiteralPath (Join-Path $root 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($manifest.wallpaper) {
              $style = [string]$manifest.wallpaper.style
              $tile = [string]$manifest.wallpaper.tile
            }
          } catch { }
          try {
            $target = Join-Path $env:USERPROFILE ('Pictures\Autowinstapp\' + $image.Name)
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
            Copy-Item -LiteralPath $image.FullName -Destination $target -Force
            $desktop = 'HKCU:\Control Panel\Desktop'
            New-ItemProperty -LiteralPath $desktop -Name 'WallPaper' -Value $target -PropertyType String -Force | Out-Null
            New-ItemProperty -LiteralPath $desktop -Name 'WallpaperStyle' -Value $style -PropertyType String -Force | Out-Null
            New-ItemProperty -LiteralPath $desktop -Name 'TileWallpaper' -Value $tile -PropertyType String -Force | Out-Null
            & RUNDLL32.EXE 'user32.dll,UpdatePerUserSystemParameters'
            try {
              Add-Type -Name Wallpaper -Namespace Autowinstapp -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint action, uint param, string value, uint flags);'
              [Autowinstapp.Wallpaper]::SystemParametersInfo(20, 0, $target, 3) | Out-Null
            } catch { }
            Write-Log ('Обои рабочего стола: ' + $image.Name)
          } catch {
            Write-Log ('Обои: ошибка — ' + $_.Exception.Message)
          }
        }
      }
      Mark 'wallpaper'
    }

    if (-not (Done 'fonts')) {
      $folder = Join-Path $root 'fonts'
      $list = Join-Path $root 'fonts.json'
      if ((Test-Path -LiteralPath $folder) -and (Test-Path -LiteralPath $list)) {
        $target = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Fonts'
        New-Item -ItemType Directory -Force -Path $target | Out-Null
        $registry = 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Fonts'
        if (-not (Test-Path -LiteralPath $registry)) { New-Item -Path $registry -Force | Out-Null }
        $count = 0
        foreach ($item in (Get-Content -LiteralPath $list -Raw -Encoding UTF8 | ConvertFrom-Json)) {
          $source = Join-Path $folder $item.file
          if (-not (Test-Path -LiteralPath $source)) { continue }
          $destination = Join-Path $target $item.file
          Copy-Item -LiteralPath $source -Destination $destination -Force
          New-ItemProperty -LiteralPath $registry -Name $item.name -Value $destination -PropertyType String -Force | Out-Null
          $count++
        }
        Write-Log ('Шрифты: ' + $count)
      }
      Mark 'fonts'
    }

    if (-not (Done 'cursors')) {
      $folder = Join-Path $root 'cursors'
      $list = Join-Path $root 'cursors.json'
      if ((Test-Path -LiteralPath $folder) -and (Test-Path -LiteralPath $list)) {
        $target = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Cursors'
        New-Item -ItemType Directory -Force -Path $target | Out-Null
        $count = 0
        foreach ($item in (Get-Content -LiteralPath $list -Raw -Encoding UTF8 | ConvertFrom-Json)) {
          $source = Join-Path $folder $item.file
          if (-not (Test-Path -LiteralPath $source)) { continue }
          $destination = Join-Path $target $item.file
          Copy-Item -LiteralPath $source -Destination $destination -Force
          New-ItemProperty -LiteralPath 'HKCU:\Control Panel\Cursors' -Name $item.name -Value $destination -PropertyType String -Force | Out-Null
          $count++
        }
        & RUNDLL32.EXE 'user32.dll,UpdatePerUserSystemParameters'
        Write-Log ('Курсоры: ' + $count)
      }
      Mark 'cursors'
    }

    if (-not (Done 'sounds')) {
      $folder = Join-Path $root 'sounds'
      $list = Join-Path $root 'sounds.json'
      if ((Test-Path -LiteralPath $folder) -and (Test-Path -LiteralPath $list)) {
        $target = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Media\Autowinstapp'
        New-Item -ItemType Directory -Force -Path $target | Out-Null
        $count = 0
        foreach ($item in (Get-Content -LiteralPath $list -Raw -Encoding UTF8 | ConvertFrom-Json)) {
          $source = Join-Path $folder $item.file
          if (-not (Test-Path -LiteralPath $source)) { continue }
          $destination = Join-Path $target $item.file
          Copy-Item -LiteralPath $source -Destination $destination -Force
          $key = 'HKCU:\' + $item.key
          if (Test-Path -LiteralPath $key) {
            Set-ItemProperty -LiteralPath $key -Name '(default)' -Value $destination
            $count++
          }
        }
        Write-Log ('Звуковая схема: ' + $count)
      }
      Mark 'sounds'
    }

    if (-not (Done 'theme')) {
      $folder = Join-Path $root 'theme'
      $list = Join-Path $root 'theme.json'
      if ((Test-Path -LiteralPath $folder) -and (Test-Path -LiteralPath $list)) {
        $item = Get-Content -LiteralPath $list -Raw -Encoding UTF8 | ConvertFrom-Json
        $source = Join-Path $folder $item.file
        if (Test-Path -LiteralPath $source) {
          $target = Join-Path $env:LOCALAPPDATA ('Microsoft\Windows\Themes\' + $item.file)
          New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
          Copy-Item -LiteralPath $source -Destination $target -Force
          New-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes' -Name 'CurrentTheme' -Value $target -PropertyType String -Force | Out-Null
          & RUNDLL32.EXE 'user32.dll,UpdatePerUserSystemParameters'
          Write-Log ('Тема оформления: ' + $item.file)
        }
      }
      Mark 'theme'
    }

    if (-not (Done 'avatar')) {
      $folder = Join-Path $root 'avatar'
      $list = Join-Path $root 'avatar.json'
      if ((Test-Path -LiteralPath $folder) -and (Test-Path -LiteralPath $list)) {
        $target = Join-Path $env:APPDATA 'Microsoft\Windows\AccountPictures'
        New-Item -ItemType Directory -Force -Path $target | Out-Null
        $sid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
        $registry = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\' + $sid
        if (-not (Test-Path -LiteralPath $registry)) { New-Item -Path $registry -Force | Out-Null }
        $count = 0
        foreach ($item in (Get-Content -LiteralPath $list -Raw -Encoding UTF8 | ConvertFrom-Json)) {
          $source = Join-Path $folder $item.file
          if (-not (Test-Path -LiteralPath $source)) { continue }
          $destination = Join-Path $target $item.file
          Copy-Item -LiteralPath $source -Destination $destination -Force
          if ($item.regName) {
            New-ItemProperty -LiteralPath $registry -Name $item.regName -Value $destination -PropertyType String -Force | Out-Null
          }
          $count++
        }
        Write-Log ('Аватар учётной записи: файлов ' + $count)
      }
      Mark 'avatar'
    }

    if (-not (Done 'lockscreen')) {
      $folder = Join-Path $root 'lockscreen'
      $list = Join-Path $root 'lockscreen.json'
      if ((Test-Path -LiteralPath $folder) -and (Test-Path -LiteralPath $list)) {
        $item = Get-Content -LiteralPath $list -Raw -Encoding UTF8 | ConvertFrom-Json
        $source = Join-Path $folder $item.file
        if (Test-Path -LiteralPath $source) {
          $target = Join-Path $env:ProgramData ('Autowinstapp\lockscreen\' + $item.file)
          New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
          Copy-Item -LiteralPath $source -Destination $target -Force
          $policy = 'HKLM:\SOFTWARE\Microsoft\Policies\PersonalizationCSP'
          if (-not (Test-Path -LiteralPath $policy)) { New-Item -Path $policy -Force | Out-Null }
          New-ItemProperty -LiteralPath $policy -Name 'LockScreenImagePath' -Value $target -PropertyType String -Force | Out-Null
          New-ItemProperty -LiteralPath $policy -Name 'LockScreenImageStatus' -Value 1 -PropertyType DWord -Force | Out-Null
          Write-Log ('Экран блокировки: ' + $item.file)
        }
      }
      Mark 'lockscreen'
    }

    if (-not (Done 'tasks')) {
      $list = Join-Path $root 'tasks.json'
      if (Test-Path -LiteralPath $list) {
        $count = 0
        $sid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
        foreach ($item in (Get-Content -LiteralPath $list -Raw -Encoding UTF8 | ConvertFrom-Json)) {
          $file = Join-Path (Join-Path $root 'tasks') $item.file
          if (-not (Test-Path -LiteralPath $file)) { continue }
          $name = $item.path + $item.name
          # В XML задачи записан SID исходного пользователя: на новой машине он
          # другой, поэтому подставляем текущий.
          $xml = [regex]::Replace((Get-Content -LiteralPath $file -Raw), 'S-1-5-21-\d+-\d+-\d+-\d+', $sid)
          $temp = Join-Path $env:TEMP ('aw-task-' + [guid]::NewGuid().ToString('N') + '.xml')
          Set-Content -LiteralPath $temp -Value $xml -Encoding Unicode
          & schtasks.exe /create /tn $name /xml $temp /f | Out-Null
          Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue
          if ($LASTEXITCODE -eq 0) { $count++ } else { Write-Log ('  задача не создана: ' + $name) }
        }
        Write-Log ('Задачи планировщика: ' + $count)
      }
      Mark 'tasks'
    }

    if (-not (Done 'services')) {
      $list = Join-Path $root 'services.json'
      if (Test-Path -LiteralPath $list) {
        $count = 0
        foreach ($item in (Get-Content -LiteralPath $list -Raw -Encoding UTF8 | ConvertFrom-Json)) {
          $key = 'HKLM:\SYSTEM\CurrentControlSet\Services\' + $item.name
          if (-not (Test-Path -LiteralPath $key)) { continue }
          $mode = switch ([int]$item.start) { 2 { 'auto' } 3 { 'demand' } 4 { 'disabled' } default { 'demand' } }
          & sc.exe config $item.name start= $mode | Out-Null
          if ($LASTEXITCODE -eq 0) { $count++ }
        }
        Write-Log ('Службы: тип запуска выставлен у ' + $count)
      }
      Mark 'services'
    }

    if (-not (Done 'env')) {
      $list = Join-Path $root 'env.json'
      if (Test-Path -LiteralPath $list) {
        $count = 0
        foreach ($item in (Get-Content -LiteralPath $list -Raw -Encoding UTF8 | ConvertFrom-Json)) {
          try {
            $scope = if ($item.scope -eq 'Machine') { 'Machine' } else { 'User' }
            [Environment]::SetEnvironmentVariable($item.name, $item.value, $scope)
            $count++
          } catch {
            Write-Log ('  переменная ' + $item.name + ': ошибка — ' + $_.Exception.Message)
          }
        }
        Write-Log ('Переменные среды: ' + $count)
      }
      Mark 'env'
    }

    if (-not (Done 'wifi')) {
      $folder = Join-Path $root 'wifi'
      if (Test-Path -LiteralPath $folder) {
        $count = 0
        foreach ($file in Get-ChildItem -LiteralPath $folder -Filter *.xml -File) {
          & netsh.exe wlan add profile filename="$($file.FullName)" | Out-Null
          if ($LASTEXITCODE -eq 0) { $count++ }
        }
        Write-Log ('Wi-Fi профили: ' + $count)
      }
      Mark 'wifi'
    }

    if (-not (Done 'power')) {
      $file = Join-Path $root 'power.json'
      if (Test-Path -LiteralPath $file) {
        $power = Get-Content -LiteralPath $file -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($power.scheme) {
          & powercfg.exe /setactive $power.scheme 2>$null
        }
        if ([int]$power.monitorAc -gt 0) { & powercfg.exe /change monitor-timeout-ac ([int]([math]::Round([int]$power.monitorAc / 60))) | Out-Null }
        if ([int]$power.monitorDc -gt 0) { & powercfg.exe /change monitor-timeout-dc ([int]([math]::Round([int]$power.monitorDc / 60))) | Out-Null }
        if ([int]$power.sleepAc -gt 0) { & powercfg.exe /change standby-timeout-ac ([int]([math]::Round([int]$power.sleepAc / 60))) | Out-Null }
        if ([int]$power.sleepDc -gt 0) { & powercfg.exe /change standby-timeout-dc ([int]([math]::Round([int]$power.sleepDc / 60))) | Out-Null }
        if ($null -ne $power.buttonAc) {
          & powercfg.exe /setacvalueindex SCHEME_CURRENT SUB_BUTTONS PBUTTONACTION ([int]$power.buttonAc) | Out-Null
          & powercfg.exe /setdcvalueindex SCHEME_CURRENT SUB_BUTTONS PBUTTONACTION ([int]$power.buttonDc) | Out-Null
          & powercfg.exe /setactive SCHEME_CURRENT | Out-Null
        }
        if ($power.hibernate) { & powercfg.exe /hibernate on 2>$null } else { & powercfg.exe /hibernate off 2>$null }
        Write-Log ('Питание: экран ' + [int]$power.monitorAc + ' с, сон ' + [int]$power.sleepAc + ' с')
      }
      Mark 'power'
    }

    Write-Log 'Перезапуск проводника'
    Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2

    Write-Log 'Готово'
    Unregister-ScheduledTask -TaskName 'AutowinstappProvision' -Confirm:$false -ErrorAction SilentlyContinue
    """;
}

