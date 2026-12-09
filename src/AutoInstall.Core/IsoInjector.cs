using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AutoInstall.Core;

/// <summary>
/// Describes which firmware the rebuilt image can boot from.
/// </summary>
public readonly record struct IsoInjectResult(bool HasBiosBoot, bool HasEfiBoot);

/// <summary>
/// Дополнительный файл или папка, которые нужно положить в образ.
/// <paramref name="Destination"/> — путь внутри ISO относительно корня.
/// </summary>
public readonly record struct MediaItem(string Source, string Destination);

/// <summary>
/// Puts an answer file and/or additional files (the snapshot payload) into a
/// Windows installation ISO. The ISO file system is read-only, so the image is
/// extracted and rebuilt with oscdimg.exe from the Windows ADK, keeping the
/// original BIOS and UEFI boot entries. The answer file is optional: an image
/// can carry only the payload and still install Windows interactively.
/// </summary>
public static class IsoInjector
{
  private const long Megabyte = 1024L * 1024L;
  private const string BiosBootFile = @"boot\etfsboot.com";
  private static readonly string[] EfiBootFiles =
  [
    @"efi\microsoft\boot\efisys.bin",
    @"efi\microsoft\boot\efisys_noprompt.bin"
  ];

  public static IsoInjectResult Inject(
    string sevenZipPath,
    string oscdimgPath,
    string sourceIso,
    string targetIso,
    byte[]? answerFile,
    string? answerFileName,
    IProgress<WorkProgress>? progress = null,
    CancellationToken cancellationToken = default,
    IReadOnlyList<MediaItem>? extra = null)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(sevenZipPath);
    ArgumentException.ThrowIfNullOrWhiteSpace(oscdimgPath);
    ArgumentException.ThrowIfNullOrWhiteSpace(sourceIso);
    ArgumentException.ThrowIfNullOrWhiteSpace(targetIso);
    progress ??= new Progress<WorkProgress>();

    if ((answerFile is null) != string.IsNullOrWhiteSpace(answerFileName))
    {
      throw new ArgumentException("Содержимое файла ответов передано без имени файла.");
    }
    if (answerFile is null && extra is not { Count: > 0 })
    {
      throw new ArgumentException("Нечего добавлять в образ: не выбран ни файл ответов, ни снимок.");
    }

    if (!File.Exists(sevenZipPath))
    {
      throw new FileNotFoundException("Не найден 7z.exe.", sevenZipPath);
    }
    if (!File.Exists(oscdimgPath))
    {
      throw new FileNotFoundException("Не найден oscdimg.exe.", oscdimgPath);
    }
    if (!File.Exists(sourceIso))
    {
      throw new FileNotFoundException($"Не найден исходный образ «{sourceIso}».", sourceIso);
    }
    if (string.Equals(Path.GetFullPath(sourceIso), Path.GetFullPath(targetIso), StringComparison.OrdinalIgnoreCase))
    {
      throw new InvalidOperationException("Исходный и новый образ не могут быть одним и тем же файлом.");
    }

    // Staging lives next to the result, because it is the one folder the user
    // has explicitly chosen and it is guaranteed to be writable.
    string staging;
    try
    {
      string candidate = Path.Combine(
        Path.GetDirectoryName(Path.GetFullPath(targetIso))!,
        "Autowinstapp-iso-" + Guid.NewGuid().ToString("N"));
      Directory.CreateDirectory(candidate);
      staging = candidate;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      staging = TempWorkspace.Create("iso-");
    }
    bool targetExisted = File.Exists(targetIso);
    long sourceSize = new FileInfo(sourceIso).Length;
    string volumeLabel = ReadVolumeLabel(sourceIso);

    try
    {
      EnsureFreeSpace(staging, sourceSize, "рабочей папке");
      EnsureFreeSpace(Path.GetDirectoryName(Path.GetFullPath(targetIso))!, sourceSize, "папке результата");

      // The image is unpacked by 7-Zip: mounting an ISO is denied on some
      // systems, while unpacking only needs read access to the file.
      RunSevenZip(
        sevenZipPath,
        ["x", "-y", "-bso0", "-bsp1", "-o" + staging, sourceIso],
        "Распаковка образа",
        sourceSize,
        progress,
        cancellationToken);

      NormalizeAttributes(staging);

      if (answerFile is not null)
      {
        progress.Report(new WorkProgress("Добавление файла ответов…", null));
        File.WriteAllBytes(Path.Combine(staging, answerFileName!), answerFile);
      }

      if (extra is { Count: > 0 })
      {
        progress.Report(new WorkProgress("Добавление снимка и скриптов…", null));
        CopyExtra(extra, staging);
      }

      string? biosBoot = ExistingFile(staging, BiosBootFile);
      string? efiBoot = EfiBootFiles
        .Select(name => ExistingFile(staging, name))
        .FirstOrDefault(path => path is not null);

      progress.Report(new WorkProgress("Сборка ISO-образа… 0%", 0));
      RunOscdimg(oscdimgPath, staging, targetIso, biosBoot, efiBoot, volumeLabel, progress, cancellationToken);

      progress.Report(new WorkProgress("Проверка результата…", null));
      (bool bios, bool efi) = InspectElTorito(targetIso);

      // oscdimg молча пропускает часть файлов (например, с атрибутами «скрытый»
      // и «системный»), поэтому сверяем содержимое образа с рабочей папкой.
      IReadOnlyList<string> missing = FindMissingFiles(sevenZipPath, targetIso, staging, cancellationToken);
      if (missing.Count > 0)
      {
        throw new InvalidOperationException(
          "В собранный образ попали не все файлы:" + Environment.NewLine +
          string.Join(Environment.NewLine, missing));
      }

      return new IsoInjectResult(bios, efi);
    }
    catch
    {
      if (!targetExisted)
      {
        TryDeleteFile(targetIso);
      }
      throw;
    }
    finally
    {
      TryDeleteDirectory(staging);
    }
  }

  private static void RunSevenZip(
    string sevenZipPath,
    string[] arguments,
    string title,
    long total,
    IProgress<WorkProgress> progress,
    CancellationToken cancellationToken)
  {
    var startInfo = new ProcessStartInfo(sevenZipPath)
    {
      UseShellExecute = false,
      CreateNoWindow = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true
    };
    foreach (string argument in arguments)
    {
      startInfo.ArgumentList.Add(argument);
    }

    using var process = new Process { StartInfo = startInfo };
    if (!process.Start())
    {
      throw new InvalidOperationException("Не удалось запустить 7z.exe.");
    }

    using var registration = cancellationToken.Register(() => TryKill(process));
    var errors = new System.Text.StringBuilder();
    process.ErrorDataReceived += (_, eventArgs) =>
    {
      if (eventArgs.Data is not null)
      {
        errors.AppendLine(eventArgs.Data);
      }
    };
    process.BeginErrorReadLine();

    var digits = new System.Text.StringBuilder();
    var buffer = new char[4096];
    int lastPercent = -1;
    int read;
    while ((read = process.StandardOutput.Read(buffer, 0, buffer.Length)) > 0)
    {
      for (int index = 0; index < read; index++)
      {
        char character = buffer[index];
        if (char.IsDigit(character))
        {
          digits.Append(character);
        }
        else
        {
          if (character == '%' &&
              int.TryParse(digits.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent) &&
              percent > lastPercent)
          {
            lastPercent = percent;
            progress.Report(new WorkProgress($"{title}… {percent}%", Math.Clamp(percent, 0, 99)));
          }
          digits.Clear();
        }
      }
    }
    process.WaitForExit();
    cancellationToken.ThrowIfCancellationRequested();

    if (process.ExitCode > 1)
    {
      string details = errors.ToString().Trim();
      throw new InvalidOperationException(
        $"{title}: 7z.exe завершился с кодом {process.ExitCode}." +
        (details.Length > 0 ? "\n\n" + details : string.Empty));
    }
  }

  /// <summary>
  /// Возвращает файлы из рабочей папки, которых нет в собранном образе. Так
  /// ловятся потери, о которых oscdimg не сообщает.
  /// </summary>
  private static IReadOnlyList<string> FindMissingFiles(
    string sevenZipPath,
    string isoPath,
    string staging,
    CancellationToken cancellationToken)
  {
    HashSet<string> present = ListArchiveFiles(sevenZipPath, isoPath, cancellationToken);
    var missing = new List<string>();
    foreach (string file in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories))
    {
      cancellationToken.ThrowIfCancellationRequested();
      string relative = Path.GetRelativePath(staging, file).Replace('/', '\\');
      if (!present.Contains(relative))
      {
        missing.Add(relative);
        if (missing.Count >= 20)
        {
          break;
        }
      }
    }

    return missing;
  }

  private static readonly Regex ArchiveLine = new(
    @"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} \S{5}\s+\d+\s+\d+\s+(.+)$",
    RegexOptions.Compiled);

  private static HashSet<string> ListArchiveFiles(
    string sevenZipPath,
    string archivePath,
    CancellationToken cancellationToken)
  {
    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var startInfo = new ProcessStartInfo(sevenZipPath)
    {
      UseShellExecute = false,
      CreateNoWindow = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      // Без этого 7-Zip печатает не-ASCII имена в кодировке консоли, и
      // сравнение с именами в рабочей папке даёт ложные расхождения.
      StandardOutputEncoding = Encoding.UTF8
    };
    startInfo.ArgumentList.Add("l");
    startInfo.ArgumentList.Add("-ba");
    startInfo.ArgumentList.Add("-sccUTF-8");
    startInfo.ArgumentList.Add(archivePath);

    using var process = new Process { StartInfo = startInfo };
    if (!process.Start())
    {
      throw new InvalidOperationException("Не удалось запустить 7z.exe.");
    }
    using var registration = cancellationToken.Register(() => TryKill(process));
    string output = process.StandardOutput.ReadToEnd();
    _ = process.StandardError.ReadToEnd();
    process.WaitForExit();
    cancellationToken.ThrowIfCancellationRequested();
    if (process.ExitCode > 1)
    {
      throw new InvalidOperationException($"7z.exe не смог прочитать собранный образ (код {process.ExitCode}).");
    }

    foreach (string line in output.Split('\n'))
    {
      Match match = ArchiveLine.Match(line.TrimEnd('\r'));
      if (match.Success)
      {
        names.Add(match.Groups[1].Value);
      }
    }

    return names;
  }

  private static string ReadVolumeLabel(string isoPath)
  {
    try
    {
      using FileStream stream = File.OpenRead(isoPath);
      var sector = new byte[2048];
      stream.Position = 16L * 2048L;
      if (stream.Read(sector, 0, sector.Length) < sector.Length)
      {
        return "AUTOINSTALL";
      }
      if (sector[1] != (byte)'C' || sector[2] != (byte)'D' || sector[3] != (byte)'0' ||
          sector[4] != (byte)'0' || sector[5] != (byte)'1')
      {
        return "AUTOINSTALL";
      }
      string label = System.Text.Encoding.ASCII.GetString(sector, 40, 32).Trim();
      return label.Length == 0 ? "AUTOINSTALL" : label;
    }
    catch (IOException)
    {
      return "AUTOINSTALL";
    }
  }
  private static void RunOscdimg(
    string oscdimgPath,
    string staging,
    string targetIso,
    string? biosBoot,
    string? efiBoot,
    string volumeLabel,
    IProgress<WorkProgress> progress,
    CancellationToken cancellationToken)
  {
    var startInfo = new ProcessStartInfo(oscdimgPath)
    {
      UseShellExecute = false,
      CreateNoWindow = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      WorkingDirectory = staging
    };
    startInfo.ArgumentList.Add("-m");
    startInfo.ArgumentList.Add("-o");
    startInfo.ArgumentList.Add("-u2");
    startInfo.ArgumentList.Add("-udfver102");
    startInfo.ArgumentList.Add("-l" + NormalizeLabel(volumeLabel));
    // Boot files are passed relative to the working directory, so paths with
    // spaces never need nested quotes inside the -bootdata argument.
    if (biosBoot is not null && efiBoot is not null)
    {
      startInfo.ArgumentList.Add($"-bootdata:2#p0,e,b{biosBoot}#pEF,e,b{efiBoot}");
    }
    else if (biosBoot is not null)
    {
      startInfo.ArgumentList.Add($"-bootdata:1#p0,e,b{biosBoot}");
    }
    else if (efiBoot is not null)
    {
      startInfo.ArgumentList.Add($"-bootdata:1#pEF,e,b{efiBoot}");
    }
    startInfo.ArgumentList.Add(staging);
    startInfo.ArgumentList.Add(targetIso);

    using var process = new Process { StartInfo = startInfo };
    if (!process.Start())
    {
      throw new InvalidOperationException("Не удалось запустить oscdimg.exe.");
    }

    using var registration = cancellationToken.Register(() => TryKill(process));
    var errors = new System.Text.StringBuilder();
    process.ErrorDataReceived += (_, eventArgs) =>
    {
      if (eventArgs.Data is not null)
      {
        errors.AppendLine(eventArgs.Data);
      }
    };
    process.BeginErrorReadLine();

    var digits = new System.Text.StringBuilder();
    var buffer = new char[4096];
    int lastPercent = -1;
    int read;
    while ((read = process.StandardOutput.Read(buffer, 0, buffer.Length)) > 0)
    {
      for (int index = 0; index < read; index++)
      {
        char character = buffer[index];
        if (char.IsDigit(character))
        {
          digits.Append(character);
        }
        else
        {
          // oscdimg reports the percentage for every processing phase, so the
          // value can go backwards; only forward movement is shown.
          if (character == '%' &&
              int.TryParse(digits.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent) &&
              percent > lastPercent)
          {
            lastPercent = percent;
            progress.Report(new WorkProgress($"Сборка ISO-образа… {percent}%", Math.Clamp(percent, 0, 99)));
          }
          digits.Clear();
        }
      }
    }
    process.WaitForExit();
    cancellationToken.ThrowIfCancellationRequested();

    if (process.ExitCode != 0)
    {
      string details = errors.ToString().Trim();
      throw new InvalidOperationException(
        $"oscdimg.exe завершился с кодом {process.ExitCode}." +
        (details.Length > 0 ? "\n\n" + details : string.Empty));
    }
  }

  private static (bool Bios, bool Efi) InspectElTorito(string isoPath)
  {
    using FileStream stream = File.OpenRead(isoPath);
    var sector = new byte[2048];
    uint catalogLba = 0;

    for (int index = 0; index < 64; index++)
    {
      stream.Position = (16L + index) * 2048L;
      int read = stream.Read(sector, 0, sector.Length);
      if (read < sector.Length)
      {
        break;
      }
      if (sector[1] != (byte)'C' || sector[2] != (byte)'D' || sector[3] != (byte)'0' ||
          sector[4] != (byte)'0' || sector[5] != (byte)'1')
      {
        break;
      }
      if (sector[0] == 0)
      {
        catalogLba = BitConverter.ToUInt32(sector, 0x47);
        break;
      }
      if (sector[0] == 255)
      {
        break;
      }
    }

    if (catalogLba == 0)
    {
      return (false, false);
    }

    stream.Position = catalogLba * 2048L;
    var catalog = new byte[2048];
    if (stream.Read(catalog, 0, catalog.Length) < catalog.Length || catalog[0] != 0x01)
    {
      return (false, false);
    }

    bool bios = false;
    bool efi = false;
    byte platform = 0;
    for (int offset = 32; offset + 32 <= catalog.Length; offset += 32)
    {
      byte id = catalog[offset];
      if (id == 0)
      {
        break;
      }
      if (id is 0x90 or 0x91)
      {
        platform = catalog[offset + 1];
        continue;
      }
      if (id != 0x88)
      {
        break;
      }
      if (platform == 0x00)
      {
        bios = true;
      }
      else if (platform == 0xEF)
      {
        efi = true;
      }
    }

    return (bios, efi);
  }

  private static void CopyExtra(IReadOnlyList<MediaItem> items, string staging)
  {
    foreach (MediaItem item in items)
    {
      string destination = Path.Combine(staging, item.Destination);
      if (Directory.Exists(item.Source))
      {
        CopyTree(item.Source, destination);
      }
      else if (File.Exists(item.Source))
      {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(item.Source, destination, overwrite: true);
        File.SetAttributes(destination, FileAttributes.Normal);
      }
    }
  }

  /// <summary>
  /// oscdimg пропускает файлы с атрибутами «скрытый» и «системный», поэтому
  /// перед сборкой снимаем нестандартные атрибуты у всей рабочей папки.
  /// </summary>
  private static void NormalizeAttributes(string folder)
  {
    foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
    {
      try
      {
        File.SetAttributes(file, FileAttributes.Normal);
      }
      catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
      {
      }
    }

    foreach (string directory in Directory.EnumerateDirectories(folder, "*", SearchOption.AllDirectories))
    {
      try
      {
        new DirectoryInfo(directory).Attributes = FileAttributes.Directory;
      }
      catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
      {
      }
    }
  }

  private static void CopyTree(string source, string destination)
  {
    Directory.CreateDirectory(destination);
    foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
    {
      string relative = Path.GetRelativePath(source, file);
      string target = Path.Combine(destination, relative);
      Directory.CreateDirectory(Path.GetDirectoryName(target)!);
      File.Copy(file, target, overwrite: true);
      File.SetAttributes(target, FileAttributes.Normal);
    }
  }

  private static string? ExistingFile(string folder, string relativePath)
  {
    string path = Path.Combine(folder, relativePath);
    return File.Exists(path) ? relativePath : null;
  }

  private static string NormalizeLabel(string label)
  {
    var builder = new System.Text.StringBuilder();
    foreach (char character in label)
    {
      if (builder.Length >= 32)
      {
        break;
      }
      if (char.IsLetterOrDigit(character) || character is ' ' or '-' or '_' or '.')
      {
        builder.Append(character);
      }
    }
    string result = builder.ToString().Trim();
    return result.Length == 0 ? "AUTOINSTALL" : result;
  }

  private static void EnsureFreeSpace(string folder, long required, string description)
  {
    string root = Path.GetPathRoot(Path.GetFullPath(folder)) ?? folder;
    long free = new DriveInfo(root).AvailableFreeSpace;
    long needed = required + 256 * Megabyte;
    if (free < needed)
    {
      throw new InvalidOperationException(
        $"Недостаточно свободного места в {description} ({root}): нужно около {FormatSize(needed)}, " +
        $"свободно {FormatSize(free)}.");
    }
  }

  private static string FormatSize(long bytes) => bytes >= 1024L * Megabyte
    ? (bytes / (double)(1024L * Megabyte)).ToString("F1", CultureInfo.CurrentCulture) + " ГБ"
    : (bytes / (double)Megabyte).ToString("F0", CultureInfo.CurrentCulture) + " МБ";

  private static void TryKill(Process process)
  {
    try
    {
      if (!process.HasExited)
      {
        process.Kill(entireProcessTree: true);
      }
    }
    catch (InvalidOperationException)
    {
    }
    catch (System.ComponentModel.Win32Exception)
    {
    }
  }

  private static void TryDeleteFile(string path)
  {
    try
    {
      if (File.Exists(path))
      {
        File.SetAttributes(path, FileAttributes.Normal);
        File.Delete(path);
      }
    }
    catch (IOException)
    {
    }
    catch (UnauthorizedAccessException)
    {
    }
  }

  private static void TryDeleteDirectory(string path)
  {
    try
    {
      if (!Directory.Exists(path))
      {
        return;
      }
      foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
      {
        try
        {
          File.SetAttributes(file, FileAttributes.Normal);
        }
        catch (IOException)
        {
        }
      }
      Directory.Delete(path, recursive: true);
    }
    catch (IOException)
    {
    }
    catch (UnauthorizedAccessException)
    {
    }
  }
}