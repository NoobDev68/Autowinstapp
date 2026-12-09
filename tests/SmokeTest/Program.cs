using System.Text;
using System.Text.Json;
using System.Xml;
using AutoInstall.Core;
using Schneegans.Unattend;

string root = AppContext.BaseDirectory;
string sampleUrl = File.ReadAllText(Path.Combine(root, "sample_url.txt")).Trim();
var sample = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
  File.ReadAllText(Path.Combine(root, "sample_params.json")))!;

var binder = new Binder();
Configuration config = binder.Bind(sample);
XmlDocument doc = binder.Generator.GenerateXml(config);
doc.DocumentElement!.PrependChild(doc.CreateComment(sampleUrl));
byte[] xml = UnattendGenerator.Serialize(doc);

string expected = File.ReadAllText(Path.Combine(root, "golden.xml"));
string actual = Encoding.ASCII.GetString(xml);
string outputPath = Path.Combine(Environment.CurrentDirectory, "smoke-output.xml");
File.WriteAllBytes(outputPath, xml);

if (expected == actual)
{
  Console.WriteLine("MATCH: generated XML is byte-identical to the reference.");
  return 0;
}

Console.WriteLine("MISMATCH");
string[] e = expected.Replace("\r\n", "\n").Split('\n');
string[] a = actual.Replace("\r\n", "\n").Split('\n');
int shown = 0;
for (int i = 0; i < Math.Max(e.Length, a.Length) && shown < 40; i++)
{
  string left = i < e.Length ? e[i] : "<missing>";
  string right = i < a.Length ? a[i] : "<missing>";
  if (left != right)
  {
    Console.WriteLine($"line {i + 1}:\n  expected: {left}\n  actual  : {right}");
    shown++;
  }
}
Console.WriteLine($"Total lines: expected {e.Length}, actual {a.Length}. Output: {outputPath}");
return 1;
