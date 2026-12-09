using Microsoft.Management.Deployment;

namespace AutoInstall.Web.Snapshot;

/// <summary>
/// Список установленных пакетов через COM-интерфейс самого winget
/// (<c>Microsoft.Management.Deployment</c>). Работает внутри процесса: не нужно
/// запускать winget.exe, а значит нет и проблемы с активацией пакета App Installer
/// из дочернего процесса.
/// </summary>
internal static class WingetComClient
{
  /// <summary>Возвращает null при успехе или текст ошибки; список отдаёт через <paramref name="packages"/>.</summary>
  public static string? TryList(out IReadOnlyList<WingetPackage> packages)
  {
    packages = [];
    try
    {
      var manager = new PackageManager();
      PackageCatalogReference reference = manager.GetLocalPackageCatalog(LocalPackageCatalog.InstalledPackages);
      ConnectResult connection = reference.Connect();
      if (connection.Status != ConnectResultStatus.Ok)
      {
        return "подключение к каталогу: " + connection.Status;
      }

      PackageCatalog catalog = connection.PackageCatalog;
      FindPackagesResult result = catalog.FindPackages(new FindPackagesOptions());
      if (result.Status != FindPackagesResultStatus.Ok)
      {
        return "поиск пакетов: " + result.Status;
      }

      var list = new List<WingetPackage>(result.Matches.Count);
      foreach (MatchResult match in result.Matches)
      {
        CatalogPackage package = match.CatalogPackage;
        string id = package.Id;
        if (string.IsNullOrWhiteSpace(id))
        {
          continue;
        }

        string version = package.InstalledVersion?.Version ?? string.Empty;
        list.Add(new WingetPackage(id, version, "winget"));
      }

      packages = list;
      return null;
    }
    catch (Exception exception)
    {
      return exception.GetType().Name + ": " + exception.Message;
    }
  }
}
