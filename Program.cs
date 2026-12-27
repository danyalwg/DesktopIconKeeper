namespace DesktopIconKeeper;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        if (args.Any(argument => string.Equals(argument, "--organize-once", StringComparison.OrdinalIgnoreCase)))
        {
            IconSnapshot snapshot = new LayoutStore().Load();
            if (snapshot.LeftIcons.Count > 0)
            {
                new DesktopIconManager().OrganizeDesktop(snapshot);
            }

            return;
        }

        Application.Run(new TrayApplicationContext());
    }
}
