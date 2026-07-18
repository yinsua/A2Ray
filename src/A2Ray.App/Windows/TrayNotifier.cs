using System.Windows.Forms;

namespace A2Ray.App.Windows;

public sealed class TrayNotifier : IDisposable
{
    private readonly NotifyIcon _notifyIcon;

    public TrayNotifier()
    {
        _notifyIcon = new NotifyIcon
        {
            Text = "A2Ray",
            Visible = true,
            Icon = System.Drawing.SystemIcons.Application
        };
    }

    public void Notify(string title, string message)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.ShowBalloonTip(3000);
    }

    public void Dispose()
    {
        _notifyIcon.Dispose();
    }
}
