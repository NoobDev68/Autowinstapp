using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;
using AutoInstall.Web.Snapshot;
using AutoInstall.Core;

namespace AutoInstall.Web;

internal static class Program
{
  [STAThread]
  private static void Main(string[] args)
  {
    // Служебный режим не должен зависеть от уже запущенного окна.
    if (args.Contains("--bundle"))
    {
      string package = args.SkipWhile(argument => argument != "--bundle").Skip(1).FirstOrDefault() ?? string.Empty;
      string folder = args.SkipWhile(argument => argument != "--bundle").Skip(2).FirstOrDefault() ?? string.Empty;
      string name = args.SkipWhile(argument => argument != "--bundle").Skip(3).FirstOrDefault() ?? "snapshot";
      try
      {
        string root = BundleBuilder.Build(package, folder, name);
        File.WriteAllText(Path.Combine(folder, "bundle.log"), "ok: " + root);
      }
      catch (Exception exception)
      {
        File.WriteAllText(Path.Combine(folder, "bundle.log"), "error: " + exception.Message);
        Environment.ExitCode = 1;
      }
      return;
    }


    if (args.Contains("--payload"))
    {
      string package = args.SkipWhile(argument => argument != "--payload").Skip(1).FirstOrDefault() ?? string.Empty;
      string output = args.SkipWhile(argument => argument != "--payload").Skip(2).FirstOrDefault() ?? string.Empty;
      try
      {
        Directory.CreateDirectory(output);
        string root = PayloadBuilder.Build(package, output);
        File.WriteAllText(Path.Combine(output, "payload.log"), "ok: " + root);
      }
      catch (Exception exception)
      {
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "payload.log"), "error: " + exception.Message);
        Environment.ExitCode = 1;
      }
      return;
    }

    if (args.Contains("--scan-apps"))
    {
      string path = args.SkipWhile(argument => argument != "--scan-apps").Skip(1).FirstOrDefault() ?? "scan-apps.json";
      string? fixture = args.SkipWhile(argument => argument != "--winget-json").Skip(1).FirstOrDefault();
      IReadOnlyList<WingetPackage>? known = fixture is not null && File.Exists(fixture)
        ? WingetClient.Parse(File.ReadAllText(fixture))
        : null;
      File.WriteAllText(
        path,
        JsonSerializer.Serialize(AppScanner.Scan(known), new JsonSerializerOptions
        {
          WriteIndented = true,
          PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }));
      return;
    }

    // A second instance would fight the first one for the WebView2 profile and
    // fail with a confusing error, so the window of the running instance is
    // activated instead.
    using Mutex singleInstance = new(initiallyOwned: true, @"Local\Autowinstapp.SingleInstance", out bool isFirstInstance);
    if (!isFirstInstance)
    {
      ActivateRunningInstance();
      return;
    }

    ApplicationConfiguration.Initialize();

    if (!Prerequisites.EnsureWebView2())
    {
      return;
    }

    ServerHost server;
    try
    {
      server = new ServerHost(args);
      server.Start();
    }
    catch (Exception exception)
    {
      MessageBox.Show(
        "Не удалось запустить Autowinstapp:\n\n" + exception.Message,
        "Autowinstapp",
        MessageBoxButtons.OK,
        MessageBoxIcon.Error);
      return;
    }

    // Development modes: keep the web server alive without the native window.
    if (args.Contains("--server"))
    {
      Thread.Sleep(Timeout.Infinite);
      return;
    }

    if (args.Contains("--browser"))
    {
      Process.Start(new ProcessStartInfo(server.Address) { UseShellExecute = true });
      Application.Run();
      server.Stop();
      return;
    }

    try
    {
      Application.Run(new MainForm(server));
    }
    finally
    {
      server.Stop();
    }
  }

  private static void ActivateRunningInstance()
  {
    IntPtr window = FindWindow(className: null, windowName: "Autowinstapp");
    if (window != IntPtr.Zero)
    {
      _ = ShowWindow(window, 9);
      _ = SetForegroundWindow(window);
      return;
    }

    MessageBox.Show(
      "Autowinstapp уже запущен.",
      "Autowinstapp",
      MessageBoxButtons.OK,
      MessageBoxIcon.Information);
  }

  [DllImport("user32.dll", CharSet = CharSet.Unicode)]
  private static extern IntPtr FindWindow(string? className, string windowName);

  [DllImport("user32.dll")]
  private static extern bool SetForegroundWindow(IntPtr window);

  [DllImport("user32.dll")]
  private static extern bool ShowWindow(IntPtr window, int command);
}


