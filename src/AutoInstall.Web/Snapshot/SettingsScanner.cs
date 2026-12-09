using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace AutoInstall.Web.Snapshot;

/// <summary>Один параметр Windows в пакете снимка.</summary>
public sealed record PackageSetting(
  string Id,
  string Category,
  string Title,
  string Tier,
  string Hive,
  string Key,
  string Name,
  string Type,
  string Value,
  string Display);

/// <summary>Результат чтения параметров.</summary>
public sealed record SettingsScanResult(bool Ok, string? Error, IReadOnlyList<PackageSetting> Items);

/// <summary>
/// Каталог настроек Windows: что именно снимается и как это потом применить.
/// Значения читаются из реестра текущего пользователя и машины; в пакет
/// попадает и число (для записи), и человекочитаемый вид (для интерфейса).
/// </summary>
public static class SettingsScanner
{
  public const string TierDefaultUser = "defaultuser";
  public const string TierMachine = "machine";

  private sealed record Definition(
    string Id,
    string Category,
    string Title,
    string Tier,
    RegistryHive Hive,
    string Key,
    string Name,
    object? Default,
    Func<object?, string> Display);

  // Только то, чего нет в генераторе файла ответов. Значение по умолчанию
  // используется, когда параметр ещё не записан в реестр: в пакет попадает
  // фактическое состояние, а не пустая строка.
  private static readonly Definition[] Catalog =
  [
    new("explorer-compact", "Проводник", "Компактный вид", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode", 0,
      value => Number(value) == 1 ? "включён" : "обычный"),
    new("explorer-show-recent", "Проводник", "Недавние файлы в Быстром доступе", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowRecent", 1,
      value => Number(value) == 0 ? "скрыты" : "показаны"),
    new("explorer-show-frequent", "Проводник", "Часто используемые папки", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowFrequent", 1,
      value => Number(value) == 0 ? "скрыты" : "показаны"),
    new("explorer-fullpath", "Проводник", "Полный путь в заголовке окна", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "FullPath", 0,
      value => Number(value) == 1 ? "показывать" : "только имя папки"),
    new("explorer-separate", "Проводник", "Открывать папки в отдельном процессе", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "SeparateProcess", 0,
      value => Number(value) == 1 ? "включено" : "выключено"),
    new("explorer-compcolor", "Проводник", "Подсветка сжатых файлов", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCompColor", 1,
      value => Number(value) == 0 ? "выключена" : "включена"),
    new("explorer-encryptcomp", "Проводник", "Подсветка зашифрованных файлов", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowEncryptComp", 0,
      value => Number(value) == 1 ? "включена" : "выключена"),
    new("taskbar-chat", "Панель задач", "Чат", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn", 1,
      value => Number(value) == 0 ? "скрыт" : "показан"),
    new("start-track-progs", "Пуск", "Недавние приложения в Пуске", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", 1,
      value => Number(value) == 0 ? "не показывать" : "показывать"),
    new("start-track-docs", "Пуск", "Недавние документы в Пуске", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackDocs", 1,
      value => Number(value) == 0 ? "не показывать" : "показывать"),
    new("clock-seconds", "Часы", "Секунды в часах", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSecondsInSystemClock", 0,
      value => Number(value) == 1 ? "показывать" : "не показывать"),
    new("notifications", "Уведомления", "Уведомления", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 1,
      value => Number(value) == 0 ? "выключены" : "включены"),
    new("tips", "Уведомления", "Подсказки и советы", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SoftLandingEnabled", 1,
      value => Number(value) == 0 ? "выключены" : "включены"),
    new("suggestions", "Уведомления", "Предложения в приложениях", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", 1,
      value => Number(value) == 0 ? "выключены" : "включены"),
    new("suggested-apps", "Уведомления", "Автоматическая установка предложенных приложений", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", 1,
      value => Number(value) == 0 ? "выключена" : "включена"),
    new("activity-feed", "Приватность", "История действий", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "EnableActivityFeed", 1,
      value => Number(value) == 0 ? "выключена" : "включена"),
    new("advertising-id", "Приватность", "Рекламный идентификатор", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 1,
      value => Number(value) == 1 ? "включён" : "выключен"),
    new("location", "Приватность", "Доступ к геолокации", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", "Allow",
      value => Text(value) == "Deny" ? "запрещён" : "разрешён"),
    new("webcam", "Приватность", "Доступ к камере", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam", "Value", "Allow",
      value => Text(value) == "Deny" ? "запрещён" : "разрешён"),
    new("microphone", "Приватность", "Доступ к микрофону", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone", "Value", "Allow",
      value => Text(value) == "Deny" ? "запрещён" : "разрешён"),
    new("telemetry", "Приватность", "Уровень телеметрии", TierMachine,
      RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 3,
      value => Number(value) switch { 0 => "безопасность", 1 => "базовый", 2 => "расширенный", 3 => "полный", _ => "по умолчанию" }),
    new("proxy-enable", "Сеть", "Прокси-сервер", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "ProxyEnable", 0,
      value => Number(value) == 1 ? "включён" : "выключен"),
    new("proxy-server", "Сеть", "Адрес прокси", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "ProxyServer", "",
      value => string.IsNullOrWhiteSpace(Text(value)) ? "не задан" : Text(value)),
    new("proxy-override", "Сеть", "Исключения прокси", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "ProxyOverride", "",
      value => string.IsNullOrWhiteSpace(Text(value)) ? "нет" : Text(value)),
    new("proxy-autoconfig", "Сеть", "Скрипт настройки прокси", TierDefaultUser,
      RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "AutoConfigURL", "",
      value => string.IsNullOrWhiteSpace(Text(value)) ? "не задан" : Text(value)),
    new("screensaver-active", "Экран", "Хранитель экрана", TierDefaultUser,
      RegistryHive.CurrentUser, @"Control Panel\Desktop", "ScreenSaveActive", "0",
      value => Text(value) == "1" ? "включён" : "выключен"),
    new("screensaver-file", "Экран", "Файл хранителя экрана", TierDefaultUser,
      RegistryHive.CurrentUser, @"Control Panel\Desktop", "SCRNSAVE.EXE", "",
      value => string.IsNullOrWhiteSpace(Text(value)) ? "нет" : Path.GetFileName(Text(value))),
    new("screensaver-timeout", "Экран", "Запуск хранителя экрана, секунд", TierDefaultUser,
      RegistryHive.CurrentUser, @"Control Panel\Desktop", "ScreenSaveTimeOut", "0",
      value => Text(value) == "0" ? "по умолчанию" : Text(value)),
    new("screensaver-secure", "Экран", "Запрос пароля при выходе из хранителя", TierDefaultUser,
      RegistryHive.CurrentUser, @"Control Panel\Desktop", "ScreenSaverIsSecure", "0",
      value => Text(value) == "1" ? "требуется" : "не требуется")
  ];

  public static IReadOnlyList<string> Ids => Catalog.Select(item => item.Id).ToArray();

  public static SettingsScanResult Scan(IReadOnlyCollection<string>? ids = null)
  {
    try
    {
      var items = new List<PackageSetting>(Catalog.Length);
      foreach (Definition definition in Catalog)
      {
        if (ids is { Count: > 0 } && !ids.Contains(definition.Id))
        {
          continue;
        }

        object? value = Read(definition.Hive, definition.Key, definition.Name);
        if (value is null)
        {
          if (definition.Default is null)
          {
            continue;
          }
          value = definition.Default;
        }

        items.Add(new PackageSetting(
          definition.Id,
          definition.Category,
          definition.Title,
          definition.Tier,
          definition.Hive == RegistryHive.LocalMachine ? "HKLM" : "HKCU",
          definition.Key,
          definition.Name,
          value is int ? "dword" : "string",
          value is int number ? number.ToString(CultureInfo.InvariantCulture) : value as string ?? string.Empty,
          definition.Display(value)));
      }

      return new SettingsScanResult(true, null, items);
    }
    catch (Exception exception)
    {
      return new SettingsScanResult(false, exception.Message, []);
    }
  }

  private static object? Read(RegistryHive hive, string key, string name)
  {
    try
    {
      using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
      using RegistryKey? subKey = baseKey.OpenSubKey(key);
      return subKey?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
    }
    catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException)
    {
      return null;
    }
  }

  private static int Number(object? value) => value switch
  {
    int number => number,
    long number => (int)number,
    _ => -1
  };

  private static string Text(object? value) => value?.ToString() ?? string.Empty;
}
