namespace DeskScape;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (args.Any(a => a.Equals("--apercu", StringComparison.OrdinalIgnoreCase)))
        {
            Application.Run(new PreviewForm(Theme.ById(Settings.Load().Theme)));
            return;
        }

        using var mutex = new Mutex(true, @"Local\DeskScape.SingleInstance", out bool first);
        if (!first)
        {
            MessageBox.Show("DeskScape est déjà lancé : son icône se trouve dans la zone de notification, près de l'horloge.",
                "DeskScape", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Application.Run(new TrayApp());
    }
}
