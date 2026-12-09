using System.Diagnostics;
using AutoInstall.Core;

// Manual harness for IsoInjector: rebuilds an ISO with an answer file
// inserted. Usage:
//   IsoTest <7z.exe> <oscdimg.exe> <source.iso> <target.iso> <answer.xml|-> [answerName] [payloadFolder]
// A dash instead of the answer file builds an image with the payload only.
if (args.Length < 5)
{
  Console.WriteLine("Usage: IsoTest <7z.exe> <oscdimg.exe> <source.iso> <target.iso> <answer.xml|-> [answerName] [payloadFolder]");
  return 2;
}

byte[]? answer = args[4] == "-" ? null : await File.ReadAllBytesAsync(args[4]);
string? answerName = answer is null ? null : args.Length > 5 ? args[5] : "autounattend.xml";

List<MediaItem> extra = [];
if (args.Length > 6 && Directory.Exists(args[6]))
{
  string payload = args[6];
  extra.Add(new MediaItem(
    Path.Combine(payload, "Scripts", "SetupComplete.cmd"),
    @"sources\$OEM$\$$\Setup\Scripts\SetupComplete.cmd"));
  extra.Add(new MediaItem(
    Path.Combine(payload, "Autowinstapp"),
    @"sources\$OEM$\$$\Setup\Autowinstapp"));
  Console.WriteLine($"Payload: {payload} (items: {extra.Count})");
}

var progress = new Progress<WorkProgress>(
  update => Console.WriteLine($"  [{update.Percent?.ToString() ?? "--"}%] {update.Status}"));

Stopwatch stopwatch = Stopwatch.StartNew();
try
{
  IsoInjectResult result = IsoInjector.Inject(
    args[0], args[1], args[2], args[3], answer, answerName, progress,
    CancellationToken.None, extra);
  Console.WriteLine(
    $"OK  bios={result.HasBiosBoot}  efi={result.HasEfiBoot}  " +
    $"size={new FileInfo(args[3]).Length:N0}  time={stopwatch.Elapsed:mm\\:ss}");
  return 0;
}
catch (Exception exception)
{
  Console.WriteLine("FAILED: " + exception);
  return 1;
}
