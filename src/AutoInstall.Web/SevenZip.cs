using System.Windows.Forms;

namespace AutoInstall.Web;

/// <summary>
/// Locates the 7-Zip console tool used to unpack installation images. The
/// 7z.exe from the official 7-Zip distribution is bundled with the application;
/// an installed 7-Zip is used as a fallback.
/// </summary>
public static class SevenZip
{
  public static string? Find()
  {
    return Candidates().FirstOrDefault(File.Exists);
  }

  private static IEnumerable<string> Candidates()
  {
    yield return Path.Combine(AppContext.BaseDirectory, "7z.exe");

    foreach (string programFiles in new[]
    {
      Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
      Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
    })
    {
      if (string.IsNullOrEmpty(programFiles))
      {
        continue;
      }
      yield return Path.Combine(programFiles, "7-Zip", "7z.exe");
    }

    string? path = Environment.GetEnvironmentVariable("PATH");
    if (!string.IsNullOrWhiteSpace(path))
    {
      foreach (string folder in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
      {
        yield return Path.Combine(folder, "7z.exe");
      }
    }
  }
}
