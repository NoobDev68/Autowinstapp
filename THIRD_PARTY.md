# Сторонние компоненты

Autowinstapp использует следующие библиотеки и программы. Все они
распространяются по свободным лицензиям; тексты лицензий лежат в исходниках и в
папке собранного приложения.

## unattend-generator

- Проект: [cschneegans/unattend-generator](https://github.com/cschneegans/unattend-generator)
- Лицензия: MIT, © Christoph Schneegans
- Где: `src/UnattendGenerator` целиком (vendored) — генерация `autounattend.xml`
- Текст лицензии: `src/UnattendGenerator/LICENSE.txt`

## Newtonsoft.Json

- Проект: [JamesNK/Newtonsoft.Json](https://github.com/JamesNK/Newtonsoft.Json)
- Лицензия: MIT
- Где: зависимость `src/UnattendGenerator`

## 7-Zip

- Проект: [7-zip.org](https://www.7-zip.org/)
- Лицензия: LGPL, © Igor Pavlov
- Где: `7z.exe` рядом с приложением — распаковка установочного ISO
- Текст лицензии: `7z-License.txt` в папке приложения

## Microsoft Edge WebView2

- Документация: [WebView2](https://learn.microsoft.com/microsoft-edge/webview2/)
- Условия: пакет SDK Microsoft.Web.WebView2
- Где: окно приложения; сам рантайм ставится отдельно и в архив не входит

## ASP.NET Core

- Проект: [dotnet/aspnetcore](https://github.com/dotnet/aspnetcore)
- Лицензия: MIT
- Где: локальный сервер интерфейса

## oscdimg.exe (Windows ADK)

- Документация: [Windows ADK](https://learn.microsoft.com/windows-hardware/get-started/adk-install)
- Условия: лицензия Microsoft для Windows ADK
- Где: не входит в архив; при необходимости скачивается компонент Deployment Tools
  в `%LOCALAPPDATA%\AutoInstall\ADK`

## winget-cli

- Проект: [microsoft/winget-cli](https://github.com/microsoft/winget-cli)
- Лицензия: MIT
- Где: не входит в архив; используется на целевой системе для установки программ
  (`winget import`), при отсутствии ставится автоматически

## ReactOS / прочие ресурсы

Проект не использует сторонних шрифтов, иконок и изображений, кроме собственных.
