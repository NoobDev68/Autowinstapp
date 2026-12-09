namespace AutoInstall.Core;

/// <summary>
/// Creates a writable working folder for temporary files. Some systems deny
/// writes to %TEMP% for portable applications, so the folder next to the
/// executable is used as a fallback.
/// </summary>
public static class TempWorkspace
{
  public static string Create(string prefix)
  {
    foreach (string root in Roots())
    {
      try
      {
        Directory.CreateDirectory(root);
        string folder = Path.Combine(root, prefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
      }
      catch (IOException)
      {
      }
      catch (UnauthorizedAccessException)
      {
      }
    }

    throw new InvalidOperationException(
      "Не удалось создать рабочую папку: запись запрещена и во временную папку, и рядом с программой.");
  }

  /// <summary>
  /// Removes a working folder created by <see cref="Create"/>; leftovers are not
  /// an error because the folder may still be locked by another process.
  /// </summary>
  public static void TryDelete(string folder)
  {
    try
    {
      if (Directory.Exists(folder))
      {
        Directory.Delete(folder, recursive: true);
      }
    }
    catch (IOException)
    {
    }
    catch (UnauthorizedAccessException)
    {
    }
  }

  private static IEnumerable<string> Roots()
  {
    yield return Path.Combine(Path.GetTempPath(), "Autowinstapp");
    yield return Path.Combine(AppContext.BaseDirectory, "tmp");
    yield return Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
      "Autowinstapp",
      "tmp");
  }
}
