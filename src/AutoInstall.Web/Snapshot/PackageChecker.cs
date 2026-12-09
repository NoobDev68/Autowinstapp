using System.Text.Json;

namespace AutoInstall.Web.Snapshot;

/// <summary>Одна проверка пакета снимка.</summary>
public sealed record PackageCheckItem(string Title, string Status, string Detail);

/// <summary>Результат проверки: список проверок и итоговые счётчики.</summary>
public sealed record PackageCheckResult(
  bool Ok,
  string? Error,
  IReadOnlyList<PackageCheckItem> Items,
  int Errors,
  int Warnings);

/// <summary>
/// Проверяет пакет, ничего не устанавливая: манифест, список программ, файлы
/// драйверов и наличие данных.
/// </summary>
public static class PackageChecker
{
  /// <summary>Бросает исключение, если пакет нельзя использовать для сборки.</summary>
  public static void EnsureUsable(string path)
  {
    PackageCheckResult check = Check(path);
    if (check.Ok)
    {
      return;
    }

    string details = string.Join("; ", check.Items
      .Where(item => item.Status == "error")
      .Select(item => item.Detail));
    throw new PackageException("Пакет не прошёл проверку: " + details);
  }

  public static PackageCheckResult Check(string path)
  {
    var items = new List<PackageCheckItem>();
    PackageManifest manifest;
    try
    {
      manifest = SnapshotStore.Load(path);
      items.Add(new PackageCheckItem("Манифест", "ok", $"формат {manifest.Format}, создан {manifest.CreatedAt}"));
    }
    catch (PackageException exception)
    {
      items.Add(new PackageCheckItem("Манифест", "error", exception.Message));
      return new PackageCheckResult(false, exception.Message, items, 1, 0);
    }

    items.Add(new PackageCheckItem("Система", "info",
      $"{manifest.Machine} · Windows {manifest.Windows}"));

    CheckApps(path, manifest, items);
    CheckDrivers(path, manifest, items);
    if (manifest.Data is { Count: > 0 })
    {
      long bytes = manifest.Data.Sum(item => item.SizeBytes);
      items.Add(new PackageCheckItem("Данные программ", "ok",
        $"папок: {manifest.Data.Count}, {FormatSize(bytes)}"));
    }
    else
    {
      CheckFolder(path, "Данные программ", Path.Combine(path, "data"), items);
    }

    if (manifest.Settings is { Count: > 0 })
    {
      items.Add(new PackageCheckItem("Настройки Windows", "ok",
        $"параметров: {manifest.Settings.Count}"));
    }
    else
    {
      CheckFolder(path, "Настройки", Path.Combine(path, "settings"), items);
    }

    if (manifest.Wallpaper is not null)
    {
      string file = Path.Combine(path, WallpaperStore.Folder, manifest.Wallpaper.FileName);
      items.Add(File.Exists(file)
        ? new PackageCheckItem("Обои", "ok", manifest.Wallpaper.FileName)
        : new PackageCheckItem("Обои", "warning", $"нет файла обоев «{manifest.Wallpaper.FileName}»"));
    }

    if (manifest.Extras is { Any: true } extras)
    {
      var parts = new List<string>();
      if (extras.Fonts > 0) parts.Add($"шрифтов: {extras.Fonts}");
      if (extras.Cursors) parts.Add("курсоры");
      if (extras.Sounds > 0) parts.Add($"звуков: {extras.Sounds}");
      if (extras.Theme is not null) parts.Add("тема");
      if (extras.Avatar) parts.Add("аватар");
      if (extras.LockScreen) parts.Add("экран блокировки");
      if (extras.Tasks > 0) parts.Add($"задач: {extras.Tasks}");
      if (extras.Services > 0) parts.Add($"служб: {extras.Services}");
      if (extras.Env > 0) parts.Add($"переменных: {extras.Env}");
      if (extras.Wifi > 0) parts.Add($"Wi-Fi: {extras.Wifi}");
      if (extras.Power) parts.Add("питание");
      items.Add(new PackageCheckItem("Дополнительно", "ok", string.Join(", ", parts)));
    }

    int errors = items.Count(item => item.Status == "error");
    int warnings = items.Count(item => item.Status == "warning");
    return new PackageCheckResult(errors == 0, null, items, errors, warnings);
  }

  private static void CheckApps(string path, PackageManifest manifest, List<PackageCheckItem> items)
  {
    if (manifest.Apps.Count == 0)
    {
      items.Add(new PackageCheckItem("Программы", "warning", "в пакет не добавлена ни одна программа"));
      return;
    }

    string file = Path.Combine(path, "apps", "winget.json");
    if (!File.Exists(file))
    {
      items.Add(new PackageCheckItem("Программы", "error", "нет файла apps\\winget.json"));
      return;
    }

    try
    {
      using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));
      if (!document.RootElement.TryGetProperty("Sources", out JsonElement sources))
      {
        items.Add(new PackageCheckItem("Программы", "error", "в файле apps\\winget.json нет списка источников"));
        return;
      }

      int found = 0;
      foreach (JsonElement source in sources.EnumerateArray())
      {
        if (source.TryGetProperty("Packages", out JsonElement packages))
        {
          found += packages.GetArrayLength();
        }
      }

      items.Add(found == manifest.Apps.Count
        ? new PackageCheckItem("Программы", "ok", $"программ: {found}, список читается")
        : new PackageCheckItem("Программы", "warning",
          $"в манифесте {manifest.Apps.Count} программ, в списке winget {found}"));
    }
    catch (Exception exception)
    {
      items.Add(new PackageCheckItem("Программы", "error", "список winget повреждён: " + exception.Message));
    }
  }

  private static void CheckDrivers(string path, PackageManifest manifest, List<PackageCheckItem> items)
  {
    if (manifest.Drivers.Count == 0)
    {
      items.Add(new PackageCheckItem("Драйверы", "info", "не выбраны"));
      return;
    }

    string folder = Path.Combine(path, "drivers");
    if (!Directory.Exists(folder))
    {
      items.Add(new PackageCheckItem("Драйверы", "warning",
        $"выбрано {manifest.Drivers.Count}, но файлы не выгружены"));
      return;
    }

    int files = Directory.EnumerateFiles(folder, "*.inf", SearchOption.AllDirectories).Count();
    items.Add(files >= manifest.Drivers.Count
      ? new PackageCheckItem("Драйверы", "ok", $"пакетов в drivers: {files}")
      : new PackageCheckItem("Драйверы", "warning",
        $"в манифесте {manifest.Drivers.Count}, в папке drivers {files} пакетов"));
  }

  private static string FormatSize(long bytes)
  {
    string[] units = ["Б", "КБ", "МБ", "ГБ", "ТБ"];
    double value = bytes;
    int index = 0;
    while (value >= 1024 && index < units.Length - 1)
    {
      value /= 1024;
      index++;
    }
    return $"{value:0.#} {units[index]}";
  }

  private static void CheckFolder(string path, string title, string folder, List<PackageCheckItem> items)  {
    if (!Directory.Exists(folder))
    {
      items.Add(new PackageCheckItem(title, "info", "пока не собирались"));
      return;
    }

    int files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Count();
    items.Add(files == 0
      ? new PackageCheckItem(title, "info", "папка пуста")
      : new PackageCheckItem(title, "ok", $"{files} файлов"));
  }
}

