# Собирает portable-папку dist\Autowinstapp: маленький Autowinstapp.exe
# и все компоненты среды выполнения рядом с ним.
# Если .NET SDK не установлен, скачивает локальную копию в .tools (без изменения системы).

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

$running = Get-Process Autowinstapp -ErrorAction SilentlyContinue
if ($running) {
    Write-Host 'Autowinstapp запущен. Закройте приложение перед сборкой.'
    exit 1
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($dotnet) {
    $dotnetPath = $dotnet.Source
    $sdk = & $dotnetPath --list-sdks | Where-Object { $_ -match '^8\.' }
    if (-not $sdk) {
        Write-Host 'Установленный dotnet не содержит SDK 8.0 — будет скачана локальная копия.'
        $dotnet = $null
    }
}

if (-not $dotnet) {
    $tools = Join-Path $root '.tools'
    $dotnetPath = Join-Path $tools 'dotnet\dotnet.exe'
    if (-not (Test-Path $dotnetPath)) {
        New-Item -ItemType Directory -Force $tools | Out-Null
        $installer = Join-Path $tools 'dotnet-install.ps1'
        Write-Host 'Скачивание .NET SDK 8.0...'
        Invoke-WebRequest 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installer
        & $installer -Channel '8.0' -InstallDir (Join-Path $tools 'dotnet') -NoPath
        if ($LASTEXITCODE -ne 0) { throw 'Не удалось установить .NET SDK.' }
    }
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

$output = Join-Path $root 'dist\Autowinstapp'
if (Test-Path $output) {
    Remove-Item -LiteralPath $output -Recurse -Force
}
New-Item -ItemType Directory -Force (Split-Path $output) | Out-Null

Write-Host 'Публикация Autowinstapp...'
& $dotnetPath publish (Join-Path $root 'src\AutoInstall.Web\AutoInstall.Web.csproj') `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false `
    -p:DebugType=None `
    -p:IsTransformWebConfigDisabled=true `
    -p:StaticWebAssetsEnabled=false `
    -o $output

if ($LASTEXITCODE -ne 0) { throw 'Сборка завершилась с ошибкой.' }

$exe = Join-Path $output 'Autowinstapp.exe'
$exeSize = (Get-Item $exe).Length
$folderSize = (Get-ChildItem $output -Recurse -File | Measure-Object Length -Sum).Sum
Write-Host ''
Write-Host "Готово: $output"
Write-Host ('Autowinstapp.exe: {0:N0} КБ' -f ($exeSize / 1KB))
Write-Host ('Вся папка:      {0:N1} МБ' -f ($folderSize / 1MB))
Write-Host 'Папку можно переносить целиком; exe без соседних файлов не запустится.'
