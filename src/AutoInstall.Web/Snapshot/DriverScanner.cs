using System.Diagnostics;
using System.Text;
using System.Text.Json;
using AutoInstall.Core;

namespace AutoInstall.Web.Snapshot;

/// <summary>Пакет драйвера, который можно перенести на чистую систему.</summary>
public sealed record DriverPackage(
  string Inf,
  string Name,
  string Provider,
  string Version,
  string Date,
  string Class,
  int Devices);

/// <summary>Результат поиска сторонних драйверов.</summary>
public sealed record DriverScanResult(bool Ok, string? Error, IReadOnlyList<DriverPackage> Drivers);

/// <summary>
/// Ищет сторонние INF-пакеты драйверов. Перечисление идёт через WMI
/// (<c>Win32_PnPSignedDriver</c>): в отличие от разбора вывода <c>pnputil</c> это
/// не зависит от языка системы. Драйверы Microsoft в список не попадают.
/// </summary>
public static class DriverScanner
{
  private const string Script = """
    $ErrorActionPreference = 'Stop'
    $items = Get-CimInstance -ClassName Win32_PnPSignedDriver |
      Where-Object { $_.InfName -and $_.InfName -like 'oem*.inf' } |
      Select-Object `
        @{n='inf';e={$_.InfName}},
        @{n='device';e={$_.DeviceName}},
        @{n='provider';e={$_.DriverProviderName}},
        @{n='version';e={$_.DriverVersion}},
        @{n='date';e={ if ($_.DriverDate) { $_.DriverDate.ToString('yyyy-MM-dd') } else { '' } }},
        @{n='class';e={$_.DeviceClass}},
        @{n='id';e={$_.DeviceID.ToUpperInvariant()}}
    $items | ConvertTo-Json -Depth 3 | Out-File -LiteralPath '__RESULT__' -Encoding utf8
    """;

  public static DriverScanResult Scan()
  {
    string workspace = TempWorkspace.Create("drivers-");
    try
    {
      string scriptFile = Path.Combine(workspace, "scan.ps1");
      string resultFile = Path.Combine(workspace, "drivers.json");
      File.WriteAllText(
        scriptFile,
        Script.Replace("__RESULT__", resultFile.Replace("'", "''")),
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

      string shell = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.System),
        @"WindowsPowerShell\v1.0\powershell.exe");

      ProcessResult result = Run(
        shell,
        $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{scriptFile}\"",
        TimeSpan.FromMinutes(2));

      if (!File.Exists(resultFile))
      {
        string detail = string.IsNullOrWhiteSpace(result.Error) ? result.Output.Trim() : result.Error.Trim();
        return new DriverScanResult(false, string.IsNullOrWhiteSpace(detail)
          ? "Не удалось получить список драйверов."
          : detail, []);
      }

      string json = File.ReadAllText(resultFile).Trim();
      if (json.Length == 0 || json == "null")
      {
        return new DriverScanResult(true, null, []);
      }

      return new DriverScanResult(true, null, Parse(json));
    }
    catch (Exception exception)
    {
      return new DriverScanResult(false, exception.Message, []);
    }
    finally
    {
      TempWorkspace.TryDelete(workspace);
    }
  }

  /// <summary>Склеивает записи об устройствах в пакеты по имени INF.</summary>
  public static IReadOnlyList<DriverPackage> Parse(string json)
  {
    using JsonDocument document = JsonDocument.Parse(json);
    JsonElement root = document.RootElement;
    // ConvertTo-Json разворачивает массив из одного элемента в объект.
    IEnumerable<JsonElement> items = root.ValueKind == JsonValueKind.Array
      ? root.EnumerateArray()
      : [root];

    var packages = new Dictionary<string, (string Name, string Provider, string Version, string Date, string Class, HashSet<string> Devices)>(
      StringComparer.OrdinalIgnoreCase);

    foreach (JsonElement item in items)
    {
      string inf = Text(item, "inf");
      if (inf.Length == 0)
      {
        continue;
      }

      string name = Text(item, "device");
      string provider = Text(item, "provider");
      string version = Text(item, "version");
      string date = Text(item, "date");
      string deviceClass = Text(item, "class");
      string deviceId = Text(item, "id");

      if (!packages.TryGetValue(inf, out var entry))
      {
        entry = (name, provider, version, date, deviceClass, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        packages[inf] = entry;
      }

      if (deviceId.Length > 0)
      {
        entry.Devices.Add(deviceId);
      }
    }

    return packages
      .Select(pair => new DriverPackage(
        pair.Key,
        string.IsNullOrWhiteSpace(pair.Value.Name) ? pair.Key : pair.Value.Name,
        pair.Value.Provider,
        pair.Value.Version,
        pair.Value.Date,
        pair.Value.Class,
        pair.Value.Devices.Count))
      .OrderBy(item => item.Class, StringComparer.CurrentCultureIgnoreCase)
      .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
      .ToList();
  }

  private static string Text(JsonElement item, string name)
  {
    return item.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
      ? value.GetString() ?? string.Empty
      : string.Empty;
  }

  private static ProcessResult Run(string executable, string arguments, TimeSpan timeout)
  {
    var startInfo = new ProcessStartInfo(executable, arguments)
    {
      UseShellExecute = false,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      CreateNoWindow = true,
      StandardOutputEncoding = Encoding.UTF8,
      StandardErrorEncoding = Encoding.UTF8
    };

    using Process process = Process.Start(startInfo)
      ?? throw new InvalidOperationException("Не удалось запустить PowerShell.");

    Task<string> output = process.StandardOutput.ReadToEndAsync();
    Task<string> error = process.StandardError.ReadToEndAsync();

    if (!process.WaitForExit((int)timeout.TotalMilliseconds))
    {
      try
      {
        process.Kill(entireProcessTree: true);
      }
      catch (Exception)
      {
        // Процесс уже завершился.
      }
      throw new TimeoutException("PowerShell не ответил за отведённое время.");
    }

    return new ProcessResult(process.ExitCode, output.GetAwaiter().GetResult(), error.GetAwaiter().GetResult());
  }

  private readonly record struct ProcessResult(int ExitCode, string Output, string Error);
}
