namespace Lunos;

static class Tests
{
    public static void Run(string folder)
    {
        Directory.CreateDirectory(folder);
        var report = Path.Combine(folder, "results.txt");
        File.WriteAllText(report, "");
        void Check(bool ok, string label)
        {
            if (!ok)
                throw new Exception(label);
            File.AppendAllText(report, "PASS   " + label + "\n");
        }
        try
        {
            var db = new Store(folder);
            db.Edit.Theme = 3;
            db.Commit();
            Check(new Store(folder).Saved.Theme == 3, "SQLite profile roundtrip");
            db.Edit.Theme = 0;
            Check(Shell.Calculate("2*(3+4)") == "14" && Shell.Calculate("1 in to cm") != null && Shell.Calculate("cmd.exe") == null, "calculator and conversion");
            foreach (var mode in new[] { "Grid", "Columns", "Master", "Monocle" })
                for (int n = 1; n <= 6; n++)
                {
                    var area = new System.Drawing.Rectangle(-1920, 0, 1900, 1000);
                    var cells = Manager.Arrange(area, n, mode, 8);
                    if (cells.Length != n || cells.Any(r => !area.Contains(r)))
                        throw new Exception(mode);
                }
            Check(true, "24 tiling scenarios");
            Win[] list = [new(1, "Budget", "calc.exe", 1), new(2, "Inbox", "mail.exe", 2)];
            Check(Shell.FilterWindows(list, "CALC").Single().Id == 1 && Shell.FilterWindows(list, "box").Single().Id == 2 && Shell.FilterWindows(list, "unmatched").Count == 0, "window filtering by process and title");
            Native.Measure();
            Check(Native.Ram > 0 && Native.Cpu >= 0, "system counters");
            Native.List();
            Check(Store.Decode(Store.Encode(db.Edit)).Themes.Count == 12, "theme roundtrip");
            bool rejected = false;
            try
            {
                Store.Check(new Palette("test", "#123456", "#000000", "#FFFFFF", "invalid"));
            }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected, "malformed theme rejection");
            var shell = new Shell(db);
            var panel = new Settings(db, shell);
            shell.Panel = panel;
            new WindowInteropHelper(panel).EnsureHandle();
            panel.CheckPages(folder);
            shell.TestSurfaces();
            Check(true, "offscreen bar, dock and widget construction");
            Check(File.Exists(Path.Combine(folder, "Home.png")), "home and settings rendering");
            panel.Exiting = true;
            panel.Close();
            File.AppendAllText(report, "COMPLETE");
        }
        catch (Exception ex) { File.AppendAllText(report, ex.ToString()); }
    }
}
partial class Shell
{
    internal void TestSurfaces()
    {
        Testing = true;
        Home();
        c.Clock = c.Battery = c.Monitor = c.Analog = c.SpeedMeter = c.Timer = c.Todo = c.Note = c.Music = true;
        c.Auto = false;
        Render();
        if (surfaces.Count < 10)
            throw new Exception("Missing surface");
        Clear();
    }
}
partial class Settings
{
    internal void CheckPages(string folder)
    {
        wizard = false;
        foreach (var name in names.Concat(steps))
        {
            page = name;
            Draw();
            var ui = (FrameworkElement)Content;
            ui.Measure(new Size(1090, 778));
            ui.Arrange(new Rect(0, 0, 1090, 778));
            ui.UpdateLayout();
            Page.BeginAnimation(OpacityProperty, null);
            if (name == "Dashboard" || name == "Themes")
            {
                var bmp = new RenderTargetBitmap(1090, 778, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(ui);
                SaveImage(bmp, Path.Combine(folder, name + ".png"));
            }
        }
    }
}
