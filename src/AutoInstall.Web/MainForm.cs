using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using AutoInstall.Core;
using AutoInstall.Web.Snapshot;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace AutoInstall.Web;

/// <summary>
/// Native window hosting the local UI in WebView2.
/// </summary>
public sealed class MainForm : Form
{
  private const int DwmwaUseImmersiveDarkMode = 20;
  private const int DwmwaBorderColor = 34;
  private const int DwmwaCaptionColor = 35;
  private const int DwmwaTextColor = 36;
  private const int DwmColorDefault = unchecked((int)0xFFFFFFFF);

  private static readonly JsonSerializerOptions RequestJsonOptions = new()
  {
    PropertyNameCaseInsensitive = true
  };

  private readonly ServerHost server;
  private WebView2 webView;

  public MainForm(ServerHost server)
  {
    this.server = server;

    Text = "Autowinstapp";
    StartPosition = FormStartPosition.CenterScreen;
    ClientSize = new Size(1460, 920);
    MinimumSize = new Size(1024, 700);
    BackColor = Color.FromArgb(238, 243, 249);
    try
    {
      Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    }
    catch
    {
      // The application icon is optional at runtime.
    }

    webView = CreateWebView();
    Controls.Add(webView);

    Shown += OnShown;
    FormClosing += (_, _) => webView.Dispose();
  }

  private async void OnShown(object? sender, EventArgs e)
  {
    Shown -= OnShown;

    Exception? lastError = null;
    string lastStage = string.Empty;
    string lastLogPath = StartupLogPath;
    foreach (string profileFolder in ProfileFolders())
    {
      string stage = "подготовка папки профиля";
      try
      {
        Directory.CreateDirectory(profileFolder);

        stage = "создание окружения WebView2";
        CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(
          browserExecutableFolder: null,
          userDataFolder: profileFolder);
        stage = "создание браузера WebView2";
        await webView.EnsureCoreWebView2Async(environment);

        CoreWebView2 core = webView.CoreWebView2;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.DownloadStarting += OnDownloadStarting;
        core.NewWindowRequested += OnNewWindowRequested;
        core.PermissionRequested += OnPermissionRequested;
        core.WebMessageReceived += OnWebMessageReceived;
        core.NavigationCompleted += async (_, _) =>
        {
          try
          {
            string result = await core.ExecuteScriptAsync("document.documentElement.dataset.theme || 'light'");
            SetTitleBarTheme(result.Contains("dark", StringComparison.OrdinalIgnoreCase));
          }
          catch
          {
            // The theme will be corrected by the page message if this fails.
          }
        };
        core.Navigate(server.Address);
        return;
      }
      catch (WebView2RuntimeNotFoundException)
      {
        ShowRuntimeMissingDialog();
        Close();
        return;
      }
      catch (Exception exception)
      {
        // A locked or damaged browser profile is the usual reason here, so the
        // next folder is tried before the start is reported as failed.
        lastStage = stage;
        lastError = exception;
        lastLogPath = LogStartupFailure(profileFolder, stage, exception);
        ResetWebView();
      }
    }

    MessageBox.Show(
      this,
      "Не удалось открыть интерфейс Autowinstapp.\n\n" +
      $"Этап: {lastStage}.\n{lastError?.Message}\n\n" +
      "Приложение попробовало несколько папок профиля WebView2.\n" +
      $"Подробности записаны в файл:\n{lastLogPath}",
      "Autowinstapp",
      MessageBoxButtons.OK,
      MessageBoxIcon.Error);
    Close();
  }

  private static WebView2 CreateWebView() => new()
  {
    Dock = DockStyle.Fill,
    DefaultBackgroundColor = Color.FromArgb(238, 243, 249)
  };

  private void ResetWebView()
  {
    try
    {
      Controls.Remove(webView);
      webView.Dispose();
    }
    catch
    {
      // A half-created browser may fail to dispose; a new control is created below.
    }
    webView = CreateWebView();
    Controls.Add(webView);
  }

  private static IEnumerable<string> ProfileFolders()
  {
    string? overrideFolder = Environment.GetEnvironmentVariable("AUTOINSTALL_WEBVIEW2_FOLDER");
    if (!string.IsNullOrWhiteSpace(overrideFolder))
    {
      string folder = overrideFolder.TrimEnd(Path.DirectorySeparatorChar);
      yield return folder;
      yield return folder + "-2";
      yield break;
    }

    string root = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
      "Autowinstapp");
    yield return Path.Combine(root, "WebView2");
    yield return Path.Combine(root, "WebView2-2");
    yield return Path.Combine(Path.GetTempPath(), "Autowinstapp", "WebView2");
    // Folder used by the previous name, so that an existing profile keeps working.
    string legacyRoot = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
      "AutoInstall");
    yield return Path.Combine(legacyRoot, "WebView2");
    yield return Path.Combine(AppContext.BaseDirectory, "profile");
  }

  private void ShowRuntimeMissingDialog()
  {
    DialogResult result = MessageBox.Show(
      this,
      "Не найден компонент Microsoft Edge WebView2 Runtime, необходимый для отображения интерфейса.\n\n" +
      "Установите его и запустите Autowinstapp снова. Открыть страницу загрузки?",
      "Autowinstapp",
      MessageBoxButtons.YesNo,
      MessageBoxIcon.Warning);
    if (result == DialogResult.Yes)
    {
      Process.Start(new ProcessStartInfo("https://go.microsoft.com/fwlink/p/?LinkId=2124703")
      {
        UseShellExecute = true
      });
    }
  }

  private static string StartupLogPath => Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "Autowinstapp",
    "startup-error.log");

  /// <summary>
  /// Writes the details of a failed start to a log file next to the settings,
  /// so that a startup problem can be diagnosed without a debugger. When the
  /// profile folder is not writable, the log goes next to the executable.
  /// </summary>
  private static string LogStartupFailure(string profileFolder, string stage, Exception exception)
  {
    string line =
      $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {stage} ({profileFolder}): " +
      $"{exception.GetType().Name} 0x{exception.HResult:X8}{Environment.NewLine}{exception}" +
      $"{Environment.NewLine}{Environment.NewLine}";
    string fallback = Path.Combine(AppContext.BaseDirectory, "startup-error.log");
    foreach (string path in new[] { StartupLogPath, fallback })
    {
      try
      {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllText(path, line);
        return path;
      }
      catch (IOException)
      {
      }
      catch (UnauthorizedAccessException)
      {
      }
    }
    return StartupLogPath;
  }

  private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
  {
    try
    {
      using JsonDocument message = JsonDocument.Parse(e.WebMessageAsJson);
      if (!message.RootElement.TryGetProperty("type", out JsonElement type))
      {
        return;
      }

      switch (type.GetString())
      {
        case "theme":
          if (message.RootElement.TryGetProperty("dark", out JsonElement dark) &&
              dark.ValueKind is JsonValueKind.True or JsonValueKind.False)
          {
            bool isDark = dark.GetBoolean();
            BeginInvoke(() => SetTitleBarTheme(isDark));
          }
          break;

        case "save":
          HandleSave(message.RootElement);
          break;

        case "inject-iso":
          HandleInjectIso(message.RootElement);
          break;

        case "choose-folder":
          HandleChooseFolder(message.RootElement);
          break;
      }
    }
    catch (JsonException)
    {
      // Ignore messages that are not ours.
    }
  }

  private void HandleSave(JsonElement message)
  {
    try
    {
      string language = message.TryGetProperty("lang", out JsonElement langElement)
        ? langElement.GetString() ?? "ru"
        : "ru";
      bool english = language == "en";
      JsonElement payload = message.GetProperty("payload");
      GenerateRequest request = payload.Deserialize<GenerateRequest>(RequestJsonOptions)
        ?? throw new InvalidOperationException("Empty generation request.");

      (byte[] bytes, string suggestedName) = server.BuildXml(request);

      using var dialog = new SaveFileDialog
      {
        FileName = suggestedName,
        Filter = english ? "Answer file (*.xml)|*.xml" : "Файл ответов (*.xml)|*.xml",
        Title = english ? "Save answer file" : "Сохранить файл ответов",
        InitialDirectory = Path.Combine(
          Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
          "Downloads")
      };

      if (dialog.ShowDialog(this) != DialogResult.OK)
      {
        PostSaveResult(ok: false, cancelled: true, error: null);
        return;
      }

      File.WriteAllBytes(dialog.FileName, bytes);
      PostSaveResult(ok: true, cancelled: false, error: null);
    }
    catch (Exception exception)
    {
      PostSaveResult(ok: false, cancelled: false, error: exception.Message);
    }
  }

  private void HandleChooseFolder(JsonElement message)
  {
    try
    {
      string language = message.TryGetProperty("lang", out JsonElement langElement)
        ? langElement.GetString() ?? "ru"
        : "ru";
      bool english = language == "en";
      using var dialog = new FolderBrowserDialog
      {
        Description = english
          ? "Select the folder for the snapshot package"
          : "Выберите папку для пакета снимка",
        UseDescriptionForTitle = true,
        SelectedPath = Path.Combine(
          Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
          "Documents")
      };

      bool ok = dialog.ShowDialog(this) == DialogResult.OK;
      PostJson(new { type = "folder-result", ok, path = ok ? dialog.SelectedPath : null, error = (string?)null });
    }
    catch (Exception exception)
    {
      PostJson(new { type = "folder-result", ok = false, path = (string?)null, error = exception.Message });
    }
  }

  private void PostJson(object payload)
  {
    if (webView.CoreWebView2 is null)
    {
      return;
    }

    string json = JsonSerializer.Serialize(
      payload,
      new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    webView.CoreWebView2.PostWebMessageAsJson(json);
  }

  private void PostSaveResult(bool ok, bool cancelled, string? error)
  {
    if (webView.CoreWebView2 is null)
    {
      return;
    }
    string json = JsonSerializer.Serialize(
      new { type = "save-result", ok, cancelled, error },
      new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    webView.CoreWebView2.PostWebMessageAsJson(json);
  }

  private void HandleInjectIso(JsonElement message)
  {
    try
    {
      string language = message.TryGetProperty("lang", out JsonElement langElement)
        ? langElement.GetString() ?? "ru"
        : "ru";
      bool english = language == "en";

      // Файл ответов и снимок вшиваются независимо: можно собрать образ только
      // с одним из них.
      bool withAnswer = !message.TryGetProperty("answer", out JsonElement answerElement) ||
        answerElement.ValueKind != JsonValueKind.False;
      string? packagePath = message.TryGetProperty("package", out JsonElement packageElement)
        ? packageElement.GetString()
        : null;
      bool withPackage = !string.IsNullOrWhiteSpace(packagePath);
      string contents = withAnswer ? (withPackage ? "both" : "answer") : "package";
      if (!withAnswer && !withPackage)
      {
        PostInjectResult(ok: false, cancelled: false, error: "Не выбрано, что вшивать в образ.", boot: null);
        return;
      }

      using var openDialog = new OpenFileDialog
      {
        Title = english ? "Select the Windows ISO image" : "Выберите ISO-образ Windows",
        Filter = english ? "ISO image (*.iso)|*.iso" : "ISO-образ (*.iso)|*.iso",
        CheckFileExists = true,
        InitialDirectory = Path.Combine(
          Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
          "Downloads")
      };
      if (openDialog.ShowDialog(this) != DialogResult.OK)
      {
        PostInjectResult(ok: false, cancelled: true, error: null, boot: null, contents);
        return;
      }

      using var saveDialog = new SaveFileDialog
      {
        Title = english ? "Save the new ISO image" : "Сохранить новый ISO-образ",
        Filter = english ? "ISO image (*.iso)|*.iso" : "ISO-образ (*.iso)|*.iso",
        FileName = Path.GetFileNameWithoutExtension(openDialog.FileName) +
          (withAnswer ? "-autounattend.iso" : "-snapshot.iso"),
        InitialDirectory = Path.GetDirectoryName(openDialog.FileName) ?? string.Empty
      };
      if (saveDialog.ShowDialog(this) != DialogResult.OK)
      {
        PostInjectResult(ok: false, cancelled: true, error: null, boot: null, contents);
        return;
      }

      string? sevenZip = SevenZip.Find();
      if (sevenZip is null)
      {
        MessageBox.Show(
          this,
          "Не найден 7z.exe, который нужен для распаковки образа.\n\n" +
          "Скопируйте папку Autowinstapp целиком: файл 7z.exe должен лежать рядом с Autowinstapp.exe.",
          "Autowinstapp",
          MessageBoxButtons.OK,
          MessageBoxIcon.Error);
        PostInjectResult(ok: false, cancelled: true, error: null, boot: null, contents);
        return;
      }

      string? oscdimg = OscdimgSetup.Ensure(this);
      if (oscdimg is null)
      {
        PostInjectResult(ok: false, cancelled: true, error: null, boot: null, contents);
        return;
      }

      byte[]? answerBytes = null;
      string? answerName = null;
      if (withAnswer)
      {
        JsonElement payload = message.GetProperty("payload");
        GenerateRequest request = payload.Deserialize<GenerateRequest>(RequestJsonOptions)
          ?? throw new InvalidOperationException("Empty generation request.");
        request.Package = withPackage ? packagePath : null;
        (answerBytes, answerName) = server.BuildXml(request);
      }

      string? payloadWorkspace = null;
      List<MediaItem> extra = [];
      if (withPackage)
      {
        try
        {
          payloadWorkspace = TempWorkspace.Create("payload-");
          string payloadRoot = PayloadBuilder.Build(packagePath!, payloadWorkspace);
          extra.Add(new MediaItem(
            Path.Combine(payloadRoot, PayloadBuilder.ScriptsFolder, PayloadBuilder.SetupCompleteName),
            @"sources\$OEM$\$$\Setup\Scripts\SetupComplete.cmd"));
          extra.Add(new MediaItem(
            Path.Combine(payloadRoot, PayloadBuilder.PayloadFolder),
            @"sources\$OEM$\$$\Setup\Autowinstapp"));
        }
        catch (Exception exception)
        {
          TempWorkspace.TryDelete(payloadWorkspace ?? string.Empty);
          PostInjectResult(ok: false, cancelled: false, error: exception.Message, boot: null, contents);
          return;
        }
      }

      IsoInjectResult? injected = null;
      Exception? failure = null;

      string stage = contents switch
      {
        "both" => "Встраивание файла ответов и снимка",
        "package" => "Встраивание снимка в образ",
        _ => "Встраивание файла ответов в образ"
      };

      using (var progress = new ProgressForm(
        "Autowinstapp — сборка ISO",
        stage,
        "Не закрывайте окно. Копирование и сборка образа занимают несколько минут."))
      {
        progress.Shown += async (_, _) =>
        {
          try
          {
            injected = await Task.Run(() => IsoInjector.Inject(
              sevenZip,
              oscdimg,
              openDialog.FileName,
              saveDialog.FileName,
              answerBytes,
              answerName,
              progress.Progress,
              progress.Token,
              extra));
          }
          catch (OperationCanceledException)
          {
            failure = new OperationCanceledException("Сборка отменена.");
          }
          catch (Exception exception)
          {
            failure = exception;
          }
          finally
          {
            progress.Finish();
          }
        };
        progress.ShowDialog(this);
      }
      TempWorkspace.TryDelete(payloadWorkspace ?? string.Empty);

      if (failure is OperationCanceledException)
      {
        PostInjectResult(ok: false, cancelled: true, error: null, boot: null, contents);
      }
      else if (failure is not null)
      {
        PostInjectResult(ok: false, cancelled: false, error: failure.Message, boot: null, contents);
      }
      else
      {
        string boot = injected is { HasBiosBoot: true, HasEfiBoot: true }
          ? "both"
          : injected is { HasBiosBoot: true }
            ? "bios"
            : injected is { HasEfiBoot: true }
              ? "efi"
              : "none";
        PostInjectResult(ok: true, cancelled: false, error: null, boot: boot, contents);
      }
    }
    catch (Exception exception)
    {
      PostInjectResult(ok: false, cancelled: false, error: exception.Message, boot: null);
    }
  }

  private void PostInjectResult(bool ok, bool cancelled, string? error, string? boot, string? contents = null)
  {
    if (webView.CoreWebView2 is null)
    {
      return;
    }
    string json = JsonSerializer.Serialize(
      new { type = "inject-result", ok, cancelled, error, boot, contents },
      new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    webView.CoreWebView2.PostWebMessageAsJson(json);
  }

  private void OnDownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e)
  {
    // The UI saves generated files through the host bridge above. This handler
    // is a fallback for any other download initiated inside the WebView.
    string fileName = Path.GetFileName(e.ResultFilePath);
    if (string.IsNullOrWhiteSpace(fileName))
    {
      fileName = "download.bin";
    }
    using var dialog = new SaveFileDialog
    {
      FileName = fileName,
      Filter = "Все файлы (*.*)|*.*",
      Title = "Сохранить файл"
    };
    if (dialog.ShowDialog(this) == DialogResult.OK)
    {
      e.ResultFilePath = dialog.FileName;
      e.Handled = true;
    }
    else
    {
      e.Cancel = true;
    }
  }

  private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
  {
    if (Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri? uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
    {
      Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }
    e.Handled = true;
  }

  private static void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
  {
    if (e.PermissionKind == CoreWebView2PermissionKind.ClipboardRead)
    {
      e.State = CoreWebView2PermissionState.Allow;
    }
  }

  private void SetTitleBarTheme(bool dark)
  {
    if (!IsHandleCreated)
    {
      return;
    }
    int value = dark ? 1 : 0;
    _ = DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkMode, ref value, sizeof(int));

    // Keep the native title bar in sync with the page theme on Windows 11.
    int caption = dark ? 0x0022150d : DwmColorDefault;
    int text = dark ? 0x00f7ede6 : DwmColorDefault;
    int border = dark ? 0x00473224 : DwmColorDefault;
    _ = DwmSetWindowAttribute(Handle, DwmwaCaptionColor, ref caption, sizeof(int));
    _ = DwmSetWindowAttribute(Handle, DwmwaTextColor, ref text, sizeof(int));
    _ = DwmSetWindowAttribute(Handle, DwmwaBorderColor, ref border, sizeof(int));
  }

  [DllImport("dwmapi.dll")]
  private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
