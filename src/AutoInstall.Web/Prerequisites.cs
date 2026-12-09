using System.Diagnostics;
using System.Net.Http;
using System.Windows.Forms;
using AutoInstall.Core;
using Microsoft.Web.WebView2.Core;

namespace AutoInstall.Web;

/// <summary>
/// Checks external components required by the app and offers to install them.
/// The .NET runtime and all libraries are already bundled next to the exe.
/// </summary>
public static class Prerequisites
{
  private const string WebView2BootstrapperUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";
  private const string WebView2InfoUrl = "https://developer.microsoft.com/microsoft-edge/webview2/";

  /// <summary>
  /// Returns the installed WebView2 Runtime version, or null when the component
  /// is not available for this process architecture.
  /// </summary>
  public static string? GetWebView2Version()
  {
    try
    {
      string version = CoreWebView2Environment.GetAvailableBrowserVersionString();
      return string.IsNullOrWhiteSpace(version) ? null : version;
    }
    catch (WebView2RuntimeNotFoundException)
    {
      return null;
    }
    catch
    {
      return null;
    }
  }

  /// <summary>
  /// Ensures WebView2 Runtime is present. Returns false when the user declines
  /// or the installation fails.
  /// </summary>
  public static bool EnsureWebView2()
  {
    string loaderPath = Path.Combine(AppContext.BaseDirectory, "WebView2Loader.dll");
    if (!File.Exists(loaderPath))
    {
      MessageBox.Show(
        "Папка приложения неполная: не найден файл WebView2Loader.dll.\n\n" +
        "Скопируйте папку Autowinstapp целиком, а не только Autowinstapp.exe.",
        "Autowinstapp",
        MessageBoxButtons.OK,
        MessageBoxIcon.Error);
      return false;
    }

    string? version = GetWebView2Version();
    if (version is not null)
    {
      return true;
    }

    DialogResult answer = MessageBox.Show(
      "Для работы Autowinstapp требуется компонент Microsoft Edge WebView2 Runtime.\n" +
      "На этом компьютере он не найден.\n\n" +
      "Скачать и установить его сейчас?\n" +
      "Потребуется подключение к интернету и около 150 МБ трафика.",
      "Autowinstapp — проверка компонентов",
      MessageBoxButtons.YesNo,
      MessageBoxIcon.Warning,
      MessageBoxDefaultButton.Button1);

    if (answer != DialogResult.Yes)
    {
      MessageBox.Show(
        "Без Microsoft Edge WebView2 Runtime приложение не сможет отобразить интерфейс.\n\n" +
        "Установить компонент можно вручную:\n" + WebView2InfoUrl,
        "Autowinstapp",
        MessageBoxButtons.OK,
        MessageBoxIcon.Information);
      return false;
    }

    Exception? failure = null;
    using var progress = new ProgressForm("Autowinstapp — установка компонента", "Подготовка Autowinstapp", "Не закрывайте окно. Это может занять несколько минут.");
    progress.Shown += async (_, _) =>
    {
      try
      {
        await InstallWebView2Async(progress.Progress, progress.Token);
      }
      catch (OperationCanceledException)
      {
        failure = new OperationCanceledException("Установка отменена.");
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
    progress.ShowDialog();

    version = GetWebView2Version();
    if (version is not null)
    {
      MessageBox.Show(
        $"Microsoft Edge WebView2 Runtime {version} установлен.\n\nЗапуск Autowinstapp…",
        "Autowinstapp",
        MessageBoxButtons.OK,
        MessageBoxIcon.Information);
      return true;
    }

    string details = failure is null ? "Компонент не обнаружен после установки." : failure.Message;
    MessageBox.Show(
      "Не удалось установить Microsoft Edge WebView2 Runtime.\n\n" +
      details + "\n\n" +
      "Скачайте и установите компонент вручную:\n" + WebView2InfoUrl,
      "Autowinstapp",
      MessageBoxButtons.OK,
      MessageBoxIcon.Error);
    return false;
  }

  private static async Task InstallWebView2Async(
    IProgress<WorkProgress> progress,
    CancellationToken cancellationToken)
  {
    string folder = TempWorkspace.Create("webview2-");
    string installerPath = Path.Combine(folder, "MicrosoftEdgeWebView2Setup.exe");

    try
    {
      progress.Report(new WorkProgress("Скачивание WebView2 Runtime…", null));

      using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
      using HttpResponseMessage response = await http.GetAsync(
        WebView2BootstrapperUrl,
        HttpCompletionOption.ResponseHeadersRead,
        cancellationToken);
      response.EnsureSuccessStatusCode();

      if (response.Content.Headers.ContentType?.MediaType is "text/html")
      {
        throw new InvalidOperationException("Сервер загрузки вернул веб-страницу вместо установщика.");
      }

      long? total = response.Content.Headers.ContentLength;
      await using (Stream source = await response.Content.ReadAsStreamAsync(cancellationToken))
      await using (FileStream target = File.Create(installerPath))
      {
        byte[] buffer = new byte[81920];
        long received = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
          await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
          received += read;
          if (total is > 0)
          {
            int percent = (int)Math.Clamp(received * 100 / total.Value, 0, 100);
            progress.Report(new WorkProgress($"Скачивание WebView2 Runtime… {percent}%", percent));
          }
        }
      }

      cancellationToken.ThrowIfCancellationRequested();
      if (new FileInfo(installerPath).Length < 100_000)
      {
        throw new InvalidOperationException("Скачанный установщик имеет подозрительно маленький размер.");
      }
      using (FileStream check = File.OpenRead(installerPath))
      {
        if (check.ReadByte() != 'M' || check.ReadByte() != 'Z')
        {
          throw new InvalidOperationException("Скачанный файл не является исполняемым файлом Windows.");
        }
      }

      progress.Report(new WorkProgress("Установка WebView2 Runtime…", null));

      var startInfo = new ProcessStartInfo(installerPath)
      {
        UseShellExecute = true,
        Arguments = "/silent /install",
        WorkingDirectory = folder
      };
      using Process process = Process.Start(startInfo)
        ?? throw new InvalidOperationException("Не удалось запустить установщик WebView2.");
      await process.WaitForExitAsync(cancellationToken);

      progress.Report(new WorkProgress("Проверка установки…", null));

      for (int attempt = 0; attempt < 60; attempt++)
      {
        if (GetWebView2Version() is not null)
        {
          return;
        }
        await Task.Delay(1000, cancellationToken);
      }

      throw new InvalidOperationException(
        $"Установщик завершился с кодом {process.ExitCode}, но WebView2 Runtime не обнаружен.");
    }
    finally
    {
      try
      {
        if (Directory.Exists(folder))
        {
          Directory.Delete(folder, recursive: true);
        }
      }
      catch
      {
        // The temporary folder can be cleaned up by the OS later.
      }
    }
  }
}
