namespace Hochkant;

static class Program
{
    /// <summary>Optionen nur für Tests: --only Prozessname, --log Datei</summary>
    [STAThread]
    static void Main(string[] args)
    {
        string Option(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        string only = Option("--only");
        using var mutex = new Mutex(true, "HochkantManager" + only, out bool first);
        if (!first) return;

        ApplicationConfiguration.Initialize();
        using var manager = new Manager(only, Option("--log"));
        using var icon = LoadIcon();
        var menu = new ContextMenuStrip();
        var pause = new ToolStripMenuItem("Pausieren") { CheckOnClick = true };
        pause.CheckedChanged += (_, _) => manager.Paused = pause.Checked;
        menu.Items.Add(pause);
        menu.Items.Add("Beenden", null, (_, _) => Application.Exit());
        using var tray = new NotifyIcon { Icon = icon, Text = "Hochkant-Manager", ContextMenuStrip = menu, Visible = true };
        Application.Run();
        tray.Visible = false;
    }

    static Icon LoadIcon()
    {
        using var s = typeof(Program).Assembly.GetManifestResourceStream("hochkant.ico");
        return new Icon(s, SystemInformation.SmallIconSize);
    }
}
