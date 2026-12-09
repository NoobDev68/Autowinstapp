using Microsoft.Win32;

namespace AutoInstall.Web.Snapshot;

/// <summary>Обои рабочего стола, скопированные в пакет снимка.</summary>
public sealed record PackageWallpaper(string FileName, string Style, string Tile);

/// <summary>
/// Копирует текущие обои в пакет: сам файл и параметры показа (стиль и
/// замощение). В пакете получается папка <c>wallpaper</c>; сценарий первого
/// входа копирует файл в профиль и включает его.
/// </summary>
public static class WallpaperStore
{
  public const string Folder = "wallpaper";

  public static PackageWallpaper? Capture(string packagePath)
  {
    string? source = null;
    string style = "10";
    string tile = "0";

    try
    {
      using RegistryKey? key = RegistryKey
        .OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default)
        .OpenSubKey(@"Control Panel\Desktop");
      source = key?.GetValue("WallPaper") as string;
      if (key?.GetValue("WallpaperStyle")?.ToString() is { Length: > 0 } capturedStyle)
      {
        style = capturedStyle;
      }
      if (key?.GetValue("TileWallpaper")?.ToString() is { Length: > 0 } capturedTile)
      {
        tile = capturedTile;
      }
    }
    catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException)
    {
      return null;
    }

    if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
    {
      return null;
    }

    string fileName = Path.GetFileName(source);
    if (string.IsNullOrWhiteSpace(fileName))
    {
      return null;
    }

    string folder = Path.Combine(packagePath, Folder);
    Directory.CreateDirectory(folder);
    File.Copy(source, Path.Combine(folder, fileName), overwrite: true);
    return new PackageWallpaper(fileName, style, tile);
  }
}
