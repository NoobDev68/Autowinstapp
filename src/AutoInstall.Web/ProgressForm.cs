using System.Windows.Forms;
using AutoInstall.Core;

namespace AutoInstall.Web;

/// <summary>
/// Modal window with a status line and a progress bar for long-running work:
/// installing a required component or building an ISO image.
/// </summary>
public sealed class ProgressForm : Form
{
  private readonly Label statusLabel;
  private readonly ProgressBar progressBar;
  private readonly Button cancelButton;
  private readonly CancellationTokenSource cancellation = new();
  private bool finished;

  public ProgressForm(string title, string heading, string hint)
  {
    Text = title;
    FormBorderStyle = FormBorderStyle.FixedDialog;
    StartPosition = FormStartPosition.CenterParent;
    MaximizeBox = false;
    MinimizeBox = false;
    ShowInTaskbar = false;
    ControlBox = false;
    ClientSize = new Size(560, 178);

    var titleLabel = new Label
    {
      Text = heading,
      Font = new Font(Font.FontFamily, 12f, FontStyle.Bold),
      AutoSize = true,
      Location = new Point(18, 16)
    };

    statusLabel = new Label
    {
      Text = "Подготовка…",
      AutoSize = false,
      Location = new Point(20, 54),
      Size = new Size(520, 24)
    };

    progressBar = new ProgressBar
    {
      Location = new Point(20, 84),
      Size = new Size(520, 18),
      Style = ProgressBarStyle.Marquee,
      MarqueeAnimationSpeed = 30
    };

    var hintLabel = new Label
    {
      Text = hint,
      AutoSize = false,
      ForeColor = SystemColors.GrayText,
      Location = new Point(20, 110),
      Size = new Size(520, 22)
    };

    cancelButton = new Button
    {
      Text = "Отмена",
      Location = new Point(438, 138),
      Size = new Size(102, 28),
      UseVisualStyleBackColor = true
    };
    cancelButton.Click += (_, _) =>
    {
      cancelButton.Enabled = false;
      statusLabel.Text = "Отмена…";
      cancellation.Cancel();
    };

    Controls.AddRange([titleLabel, statusLabel, progressBar, hintLabel, cancelButton]);

    Progress = new Progress<WorkProgress>(UpdateProgress);
    FormClosing += (_, _) =>
    {
      if (!finished)
      {
        cancellation.Cancel();
      }
    };
  }

  public IProgress<WorkProgress> Progress { get; }

  public CancellationToken Token => cancellation.Token;

  public void Finish()
  {
    if (finished || IsDisposed)
    {
      return;
    }
    finished = true;
    if (InvokeRequired)
    {
      BeginInvoke(new Action(Finish));
      return;
    }
    Close();
  }

  private void UpdateProgress(WorkProgress progress)
  {
    if (IsDisposed || finished)
    {
      return;
    }

    statusLabel.Text = progress.Status;
    if (progress.Status.StartsWith("Установка", StringComparison.Ordinal) ||
        progress.Status.StartsWith("Проверка", StringComparison.Ordinal))
    {
      cancelButton.Enabled = false;
    }
    if (progress.Percent is int percent)
    {
      progressBar.Style = ProgressBarStyle.Continuous;
      progressBar.Value = Math.Clamp(percent, 0, 100);
    }
    else
    {
      progressBar.Style = ProgressBarStyle.Marquee;
    }
  }
}
