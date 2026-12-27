namespace DesktopIconKeeper;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly DesktopIconManager _desktopIconManager = new();
    private readonly LayoutStore _layoutStore = new();
    private readonly NotifyIcon _notifyIcon;

    public TrayApplicationContext()
    {
        StartupManager.EnsureRegistered();

        _notifyIcon = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application,
            Text = "Desktop Icon Keeper",
            Visible = true,
            ContextMenuStrip = CreateMenu()
        };

        _notifyIcon.DoubleClick += (_, _) => RestoreSavedLayout();

        Application.Idle += OnFirstIdle;
    }

    private ContextMenuStrip CreateMenu()
    {
        ContextMenuStrip menu = new();

        menu.Items.Add("Refresh / Organize Desktop", null, (_, _) => OrganizeDesktop());
        menu.Items.Add("Save Current Layout", null, (_, _) => SaveCurrentLayout());
        menu.Items.Add("Restore Saved Layout", null, (_, _) => RestoreSavedLayout());
        menu.Items.Add("Clear Saved Layout", null, (_, _) => ClearSavedLayout());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitApplication());

        return menu;
    }

    private void OnFirstIdle(object? sender, EventArgs eventArgs)
    {
        Application.Idle -= OnFirstIdle;

        IconSnapshot snapshot = _layoutStore.Load();
        string bootId = StartupManager.CurrentBootId();
        if (snapshot.LeftIcons.Count == 0 || string.Equals(snapshot.LastRestoredBootId, bootId, StringComparison.Ordinal))
        {
            return;
        }

        RunAction("Startup layout restored", () =>
        {
            _desktopIconManager.RestoreSavedLayout(snapshot);
            snapshot.LastRestoredBootId = bootId;
            _layoutStore.Save(snapshot);
        });
    }

    private void OrganizeDesktop()
    {
        IconSnapshot snapshot = _layoutStore.Load();
        if (snapshot.LeftIcons.Count == 0)
        {
            ShowMessage("No saved layout", "Arrange the icons you want to keep on the left, then choose Save Current Layout.");
            return;
        }

        RunAction("Desktop organized", () => _desktopIconManager.OrganizeDesktop(snapshot));
    }

    private void SaveCurrentLayout()
    {
        RunAction("Layout saved", () => _desktopIconManager.SaveCurrentLeftLayout(_layoutStore));
    }

    private void RestoreSavedLayout()
    {
        IconSnapshot snapshot = _layoutStore.Load();
        if (snapshot.LeftIcons.Count == 0)
        {
            ShowMessage("No saved layout", "Arrange the icons you want to keep on the left, then choose Save Current Layout.");
            return;
        }

        RunAction("Layout restored", () => _desktopIconManager.RestoreSavedLayout(snapshot));
    }

    private void ClearSavedLayout()
    {
        _layoutStore.Clear();
        ShowMessage("Layout cleared", "The saved left-side icon layout was deleted.");
    }

    private void ExitApplication()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        Application.Exit();
    }

    private void RunAction(string successTitle, Action action)
    {
        try
        {
            action();
            ShowMessage(successTitle, "Desktop Icon Keeper finished the requested action.");
        }
        catch (Exception exception)
        {
            ShowMessage("Desktop Icon Keeper error", exception.Message, ToolTipIcon.Error);
        }
    }

    private void ShowMessage(string title, string message, ToolTipIcon icon = ToolTipIcon.Info)
    {
        _notifyIcon.ShowBalloonTip(3500, title, message, icon);
    }
}
