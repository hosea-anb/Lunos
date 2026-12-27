namespace Lunos;

partial class Settings : Window
{
    readonly Store db;
    readonly Shell shell;
    Config c => db.Edit;
    string page = "Dashboard";
    bool wizard;
    int step;
    string[] steps = ["Dashboard", "Themes", "Layout", "Wallpapers", "Widgets", "Shortcuts", "Startup", "Review"];
    string[] names = ["Dashboard", "Appearance", "Themes", "Wallpapers", "Top bar", "Dock", "Launcher", "Window manager", "Workspaces", "Widgets", "Notifications", "Shortcuts", "Audio", "Monitors", "Performance", "Startup", "Backup", "Advanced", "About"];
    string icons = "\uE80F\uE790\uE771\uE91B\uE8A9\uECA5\uE721\uE8A1\uECAA\uECA5\uEA8F\uE765\uE767\uE7F4\uE9D9\uE768\uE74E\uE713\uE946";
    public bool Exiting;
    internal Settings(Store data, Shell host)
    {
        db = data;
        shell = host;
        Skin(c.Current);
        InitializeComponent();
        DataContext = db;
        Search.TextChanged += (_, _) => Menu();

        Closing += (_, e) => { if (!Exiting && shell.Live) { e.Cancel = true; Hide(); } else if (!Exiting) { e.Cancel = true; Dispatcher.BeginInvoke(() => App.ExitNow()); } };
        wizard = db.Read("main") == null;
        Draw();
    }
    void Drag(object s, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
            Max(null, null);
        else if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }
    void Min(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Max(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void Quit(object s, RoutedEventArgs e) => App.ExitNow();
    void Dismiss(object s, RoutedEventArgs e) => Close();
    void Apply(object s, RoutedEventArgs e) => Guard(() =>
    {
        if (!Ask("Apply these changes now?\n\n" + Summary() + "\n\nExplorer stays running. Use Restore Windows desktop to stop the shell."))
            return;
        db.Edit.Copy();
        shell.Stop();
        db.Commit();
        try
        {
            shell.Start();
        }
        catch { shell.Stop(); throw; }
        wizard = false;
        Open("Dashboard");
    });
    string Summary() => c.Current.Name + "   /   " + (c.ChangeWall ? (c.Rotate ? "Rotating images • " : "") + c.Wallpaper : "Keep Windows wallpaper") + "\n" + string.Join("  •  ", new[] { c.Bar ? "Top bar" : null, c.Dock ? "Dock" : null, c.Auto ? "Automatic window tiling" : null, c.Wave ? "System audio visualization" : null, c.Startup ? "Start at sign-in" : "No startup", c.Analog || c.Battery || c.SpeedMeter || c.Todo || c.Clock || c.Monitor || c.Note || c.Timer || c.Music ? "Widgets" : null }.Where(t => t != null)) + "\nLauncher   Alt + " + c.Key + "     /     Exit   Ctrl + Alt + " + c.EscapeKey;
    void Cancel(object s, RoutedEventArgs e)
    {
        db.Edit = db.Saved.Copy();
        Draw();
    }
    void Restore(object s, RoutedEventArgs e) => Guard(() => { shell.Stop(); Shell.Startup(false); db.Edit.Startup = db.Saved.Startup = false; db.Save(); db.Status = "Desktop restored   /   Sign-in launch off"; Open("Dashboard"); });
    public void Open(string name)
    {
        wizard = false;
        page = name;
        Draw();
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }
    void Menu()
    {
        Nav.Children.Clear();
        for (int i = 0; i < names.Length; i++)
        {
            var name = names[i];
            if (!name.Contains(Search.Text, StringComparison.OrdinalIgnoreCase))
                continue;
            if (Search.Text == "" && i is 0 or 4 or 10 or 15)
            {
                var label = T(new Dictionary<int, string> { { 0, "PERSONALIZE" }, { 4, "DESKTOP" }, { 10, "SYSTEM" }, { 15, "PREFERENCES" } }[i], 10, "muted", true);
                label.Margin = new(14, 14, 0, 7);
                Nav.Children.Add(label);
            }
            var key = name == page ? "accent" : "ink";
            var b = Btn(H(I(icons[i].ToString(), 16, key), T("    " + name, 14, key, name == page)), () => Open(name));
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Background = name == page ? B("tint") : Brushes.Transparent;
            b.Margin = new(0, 1, 0, 1);
            Nav.Children.Add(b);
        }
    }
    void Add(params UIElement[] elements)
    {
        foreach (var el in elements)
            Page.Children.Add(el);
    }
    TextBlock Sub(string title)
    {
        var t = T(title, 17, "ink", true);
        t.Margin = new(0, 16, 0, 8);
        return t;
    }
    void Row(string name, string detail, UIElement right) => Add(Box(Pair(V(T(name, 15, "ink", true), T(detail, 13, "muted")), right)));
    Button Toggle(bool on, Action<bool> set)
    {
        var b = Btn(on ? "On    ●" : "○    Off", () => { set(!on); Draw(); }, on);
        b.Width = 80;
        return b;
    }
    void Flag(string n, string d, bool val, Action<bool> set) => Row(n, d, Toggle(val, set));
    void Num(string n, int v, int lo, int hi, Action<int> set)
    {
        var t = T(v.ToString(), 14, "accent", true);
        t.Width = 42;
        var slider = new Slider { Minimum = lo, Maximum = hi, Value = v, Width = 175, VerticalAlignment = VerticalAlignment.Center, IsSnapToTickEnabled = true, Margin = new(10) };
        slider.ValueChanged += (_, _) => { set((int)slider.Value); t.Text = ((int)slider.Value).ToString(); };
        slider.PreviewMouseLeftButtonUp += (_, _) => Dispatcher.BeginInvoke(Draw);
        Add(Box(Pair(T(n, 15), H(slider, t))));
    }
    void Choices(string title, string current, string[] options, Action<string> choose)
    {
        var p = new WrapPanel();
        foreach (var opt in options)
            p.Children.Add(Btn(opt, () => { choose(opt); Draw(); }, opt == current));
        Add(Sub(title), p);
    }
    TextBox Field(string name, string val, Action<string> set)
    {
        var t = new TextBox { Text = val, MinWidth = 180 };
        t.TextChanged += (_, _) => set(t.Text);
        Add(Box(Pair(T(name), t)));
        return t;
    }
    void Preview()
    {
        var g = new Grid { Height = 215, ClipToBounds = true };
        try
        {
            g.Background = new ImageBrush(Art.Picture(c.Wallpaper)) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Center };
        }
        catch { g.Background = B("chip"); }
        if (c.Bar)
        {
            var bar = Box(Pair(T("  ◈     1    2    3    4    5", 11, "accent", true), T(DateTime.Now.ToString("ddd   MMM d      HH:mm") + "     ", 11)), "card", 6, 10);
            bar.Margin = new(10);
            bar.VerticalAlignment = VerticalAlignment.Top;
            g.Children.Add(bar);
        }
        var caption = V(T("L U N O S    •    D E S K T O P", 11, "ink", true), T(c.Current.Name, 28, "ink", true));
        foreach (TextBlock t in caption.Children)
            t.Foreground = Brushes.White;
        caption.Margin = new(c.Edge == "Left" && c.Dock ? 75 : 28, 0, 0, 0);
        caption.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(caption);
        if (c.Dock)
        {
            var dock = Stack(c.Edge == "Bottom", "\uE721\uE8B7\uE774\uE756\uE713".Select((i, n) => { var t = I(i.ToString(), c.Size * .36, n % 2 == 0 ? "accent" : "ink"); t.Margin = new(7); return (UIElement)t; }).ToArray());
            var box = Box(dock, "card", 3, 13);
            box.HorizontalAlignment = c.Edge == "Bottom" ? HorizontalAlignment.Center : c.Edge == "Left" ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            box.VerticalAlignment = c.Edge == "Bottom" ? VerticalAlignment.Bottom : VerticalAlignment.Center;
            box.Margin = new(12);
            g.Children.Add(box);
        }
        g.SizeChanged += (_, _) => g.Clip = new RectangleGeometry(new Rect(g.RenderSize), 18, 18);
        Add(g);
    }
    void Draw()
    {
        Skin(c.Current);
        Page.Children.Clear();
        Menu();
        Scroll.ScrollToTop();
        Fade(Page, c);
        var heading = T(wizard && step == 0 ? "Welcome to Lunos" : page, 30, "ink", true);
        heading.Margin = new(0, 0, 0, 14);
        if (wizard)
        {
            Add(Pair(heading, H(Btn("Back", () => { if (step == 0) Open("Dashboard"); else { page = steps[--step]; Draw(); } }), Btn(step == 7 ? "Apply desktop" : $"Next   {step + 1} / 8", () => { if (step == 7) Apply(null, null); else { page = steps[++step]; Draw(); } }, true))));
        }
        else
            Add(heading);
        if (wizard || page is "Dashboard" or "Appearance" or "Wallpapers" or "Themes" or "Dock" or "Top bar")
            Preview();
        switch (page)
        {
            case "Dashboard":
                Add(Sub("Your desktop"), T(Summary(), 14, "muted"));
                Flag("Floating top bar", "Workspaces, system activity and quick controls", c.Bar, v => c.Bar = v);
                Flag("Application dock", "Pinned shortcuts and running windows", c.Dock, v => c.Dock = v);
                Row("Desktop style", c.Current.Name, Btn("Browse themes", () => Open("Themes")));
                Add(Sub("Quick actions"), H(Btn("Home", shell.Home), Btn("Switch windows", shell.SwitchWindows), Btn("Tray icons", shell.OpenTray)), H(Btn("Setup guide", () => { wizard = true; step = 0; Draw(); }), Btn("Open launcher", shell.Launch), Btn("Control center", shell.Controls)));
                Native.Measure();
                using (var p = Process.GetCurrentProcess())
                    Add(Sub("System activity"), T(Native.Stats + "     /     Lunos  " + p.WorkingSet64 / 1048576 + " MB", 14, "muted"));
                break;
            case "Review":
                Add(Sub("Ready to apply"), T(Summary()));
                break;
            case "Layout":
                Choices("Choose a starting layout", "", ["Minimal", "Linux Tiling", "Floating Dock", "Productivity", "Gaming"], v => { c.Bar = v != "Floating Dock"; c.Dock = v != "Minimal"; c.Auto = v == "Linux Tiling"; c.Monitor = v == "Productivity"; c.Hide = c.Economy = v == "Gaming"; });
                break;
            case "Themes":
                var grid = new WrapPanel();
                foreach (var t in c.Themes)
                {
                    var sw = H();
                    foreach (var color in new[] { t.Back, t.Surface, t.Text, t.Accent })
                        sw.Children.Add(new Border { Background = Paint(color), CornerRadius = new(12), Width = 23, Height = 23, Margin = new(2) });
                    var b = Btn(V(sw, T(t.Name, 13, t == c.Current ? "accent" : "ink", true)), () => { c.Theme = c.Themes.IndexOf(t); Draw(); });
                    b.Width = 158;
                    b.Height = 75;
                    if (t == c.Current)
                        b.Background = B("tint");
                    grid.Children.Add(b);
                }
                Add(Sub("Color palettes"), grid, H(Btn("Customize", () => Open("Appearance")), Btn("Import JSON", () => Import(true)), Btn("Export theme", () => Export(true))));
                break;
            case "Appearance":
                Num("Panel opacity (%)", c.Opacity, 40, 100, v => c.Opacity = v);
                Num("Animation speed (%)", c.Speed, 25, 200, v => c.Speed = v);
                var t0 = c.Current;
                string name = t0.Name + " copy", bg = t0.Back, surface = t0.Surface, ink = t0.Text, accent = t0.Accent;
                Add(Sub("Create a palette"));
                Field("Name", name, v => name = v);
                Field("Background", bg, v => bg = v);
                Field("Panels", surface, v => surface = v);
                Field("Text", ink, v => ink = v);
                Field("Accent", accent, v => accent = v);
                Add(Btn("Save as new theme", () => { var val = new Palette(name, bg, surface, ink, accent); Store.Check(val); c.Theme = c.Themes.Count; c.Themes.Add(val); Draw(); }, true));
                break;
            case "Wallpapers":
                Flag("Apply wallpaper", "Revert to your previous static image on exit", c.ChangeWall, v => c.ChangeWall = v);
                Choices("Original landscapes", c.Wallpaper, Art.Names, v => { c.Wallpaper = v; c.ChangeWall = true; });
                Add(Btn("Browse local image", () => { var f = new Microsoft.Win32.OpenFileDialog { Filter = "Image|*.jpg;*.jpeg;*.png;*.bmp" }; if (f.ShowDialog() == true) { Art.Picture(f.FileName); c.Wallpaper = f.FileName; c.ChangeWall = true; Draw(); } }), Btn("Extract accent from image", () => { var im = new FormatConvertedBitmap(new TransformedBitmap(Art.Picture(c.Wallpaper), new ScaleTransform(16d / Art.Picture(c.Wallpaper).PixelWidth, 16d / Art.Picture(c.Wallpaper).PixelHeight)), PixelFormats.Bgra32, null, 0); var pixels = new byte[im.PixelWidth * im.PixelHeight * 4]; im.CopyPixels(pixels, im.PixelWidth * 4, 0); var col = Enumerable.Range(0, pixels.Length / 4).Select(i => Color.FromRgb(pixels[i * 4 + 2], pixels[i * 4 + 1], pixels[i * 4])).OrderByDescending(x => Math.Abs(x.R - x.B) + Math.Abs(x.G - x.B) + x.R * .3 + x.G * .4).First(); c.Themes.Add(c.Current with { Name = "From wallpaper", Accent = Blend(col, Colors.White, .25).ToString().Remove(1, 2) }); c.Theme = c.Themes.Count - 1; Draw(); }));
                Flag("Rotate static images", "Cycle through your playlist or all three landscapes", c.Rotate, v => { c.Rotate = v; if (v) c.ChangeWall = true; });
                Num("Rotation interval (minutes)", c.Period, 1, 120, v => c.Period = v);
                Add(Btn("Add current image to playlist", () => { if (!c.Playlist.Contains(c.Wallpaper)) c.Playlist.Add(c.Wallpaper); Draw(); }));
                foreach (var file in c.Playlist.ToArray())
                    Row(Path.GetFileName(file), "", Btn("Remove", () => { c.Playlist.Remove(file); Draw(); }));
                break;
            case "Dock":
                Flag("Show dock", "Position within the Windows work area", c.Dock, v => c.Dock = v);
                Choices("Position", c.Edge, ["Bottom", "Left", "Right"], v => c.Edge = v);
                Num("Icon size", c.Size, 24, 72, v => c.Size = v);
                Flag("Running windows", "Show open applications beside pins", c.Running, v => c.Running = v);
                Flag("Auto-hide", "Move the pointer to the work area edge to reveal", c.Hide, v => c.Hide = v);
                Add(Sub("Pinned applications"));
                foreach (var pin in c.Pins.ToArray())
                    Row(Path.GetFileNameWithoutExtension(pin), pin, Btn("Remove", () => { c.Pins.Remove(pin); Draw(); }));
                Add(Btn("Pin an application", () => { var f = new Microsoft.Win32.OpenFileDialog { Filter = "Application|*.exe;*.lnk" }; if (f.ShowDialog() == true && !c.Pins.Contains(f.FileName)) { c.Pins.Add(f.FileName); Draw(); } }), Btn("Windows taskbar settings", () => Go("ms-settings:taskbar")));
                break;
            case "Top bar":
                Flag("Show top bar", "Floating across the display", c.Bar, v => c.Bar = v);
                Num("Bar height", c.Height, 32, 64, v => c.Height = v);
                Flag("Clock seconds", "Update the time every second", c.Seconds, v => c.Seconds = v);
                Add(Sub("Module order"));
                var mods = c.Modules.Split(',').ToList();
                foreach (var m in mods.ToArray())
                {
                    var i = mods.IndexOf(m);
                    Row(m, "", H(Btn("Earlier", () => { mods.RemoveAt(i); mods.Insert(Math.Max(i - 1, 0), m); c.Modules = string.Join(",", mods); Draw(); }), Btn("Hide", () => { mods.Remove(m); c.Modules = string.Join(",", mods); Draw(); })));
                }
                Add(Btn("Reset modules", () => { c.Modules = new Config().Modules; Draw(); }));
                break;
            default:
                More();
                break;
        }
    }
    void Export(bool theme)
    {
        var f = new Microsoft.Win32.SaveFileDialog { Filter = "JSON|*.json", FileName = theme ? "Palette" : "Lunos-profile" };
        if (f.ShowDialog() == true)
            File.WriteAllText(f.FileName, theme ? JsonSerializer.Serialize(c.Current) : Store.Encode(c));
    }
    void Import(bool theme)
    {
        var f = new Microsoft.Win32.OpenFileDialog { Filter = "JSON|*.json" };
        if (f.ShowDialog() != true)
            return;
        var data = File.ReadAllText(f.FileName);
        if (theme)
        {
            var t = JsonSerializer.Deserialize<Palette>(data);
            Store.Check(t);
            c.Theme = c.Themes.Count;
            c.Themes.Add(t);
        }
        else
        {
            var imported = Store.Decode(data);
            imported.Startup = imported.Wave = imported.Auto = imported.ChangeWall = false;
            db.Edit = imported;
        }
        Draw();
    }
    void More()
    {
        switch (page)
        {
            case "Window manager":
                Flag("Automatic tiling", "Rearrange resizable windows as the window list changes", c.Auto, v => c.Auto = v);
                Choices("Layout", c.Layout, ["Master", "Columns", "Grid", "Monocle"], v => c.Layout = v);
                Num("Inner gap", c.Gap, 0, 40, v => c.Gap = v);
                Num("Outer gap", c.Margin, 0, 60, v => c.Margin = v);
                Field("Exclude process names, separated by commas", c.Exclude, v => c.Exclude = v);
                Add(Btn("Tile windows now", () => { if (Ask("Move and resize eligible windows now?")) { shell.Wm.Windows = Native.List(); shell.Wm.Tile(c); } }), Btn("Undo window moves", shell.Wm.Restore));
                break;
            case "Workspaces":
                Add(T("Assign an open window using its dock menu. Switching groups minimizes assigned windows and leaves unassigned apps visible."));
                for (int i = 0; i < 5; i++)
                {
                    int j = i;
                    Field("Workspace " + (j + 1), c.Names[j], v => c.Names[j] = v);
                }
                foreach (var pair in shell.Wm.groups.Values)
                    Add(T(pair.w.Title + "   /   " + c.Names[pair.space]));
                break;
            case "Widgets":
                Add(T("Drag a widget to place it. Positions are saved on release."));
                Flag("Lock positions", "Prevent widgets from moving", c.Locked, v => c.Locked = v);
                Flag("Analog clock", "Local time", c.Analog, v => c.Analog = v);
                Flag("Network speed", "Combined traffic on active interfaces", c.SpeedMeter, v => c.SpeedMeter = v);
                Flag("Battery", "Charge and power source", c.Battery, v => c.Battery = v);
                Flag("Checklist", "Separate tasks with a vertical bar (|). Click to finish.", c.Todo, v => c.Todo = v);
                Field("Tasks", c.Tasks, v => c.Tasks = v);
                Flag("Digital clock", "Time and date", c.Clock, v => c.Clock = v);
                Flag("System monitor", "CPU, memory and system drive", c.Monitor, v => c.Monitor = v);
                Flag("Sticky note", "Edit your note below", c.Note, v => c.Note = v);
                Field("Note", c.Memo, v => c.Memo = v);
                Flag("Focus timer", "Click the widget to start or pause", c.Timer, v => c.Timer = v);
                Num("Focus minutes", c.Minutes, 1, 120, v => c.Minutes = v);
                Num("Widget scale (%)", c.WidgetSize, 60, 160, v => c.WidgetSize = v);
                Add(Btn("Reset positions", () => c.Points.Clear()));
                break;
            case "Audio":
                Flag("Media widget", "Show the current Windows media session", c.Music, v => c.Music = v);
                Flag("Output visualizer", "Capture playback levels locally while active. No recording.", c.Wave, v => c.Wave = v);
                Add(Btn("Audio mixer", () => Go("ms-settings:apps-volume")), Btn("Input and output devices", () => Go("ms-settings:sound")));
                break;
            case "Shortcuts":
            case "Launcher":
                Add(Box(T("Ctrl + Alt + D     Home panel\nCtrl + Alt + W     Switch windows\nCtrl + Alt + A     Control center", 15)));
                Choices("Launcher   /   Alt +", c.Key, ["Space", "Oem3", "L", "F2", "F3"], v => c.Key = v);
                Choices("Emergency exit   /   Ctrl + Alt +", c.EscapeKey, ["F12", "F11", "F10"], v => c.EscapeKey = v);
                Add(Sub("When automatic tiling is on"), T("Alt + H / J / K / L     Focus left, down, up or right\nAlt + Shift + direction     Swap windows\nAlt + Ctrl + direction     Resize window\nAlt + Enter     Open terminal\nAlt + Q     Confirm window close\nAlt + F     Toggle floating\nAlt + M     Monocle\nAlt + 1–5     Switch group\nAlt + Shift + 1–5     Assign last window"), Sub("Search"), T("Type an app name, settings page, calculation, or conversion such as 12 km to mi. Type > for commands."), Btn("Open launcher", shell.Launch));
                break;
            case "Monitors":
                Flag("Every display", "Otherwise use one display", c.All, v => c.All = v);
                Choices("Single display", c.Screen, F.Screen.AllScreens.Select(s => s.DeviceName).ToArray(), v => { c.All = false; c.Screen = v; });
                foreach (var s in F.Screen.AllScreens)
                    Add(Box(T($"{s.DeviceName}     {s.Bounds.Width} × {s.Bounds.Height}     {Native.Scale(s):P0}")));
                break;
            case "Performance":
                Flag("Economy mode", "Fewer updates and no transitions", c.Economy, v => c.Economy = v);
                Flag("Animations", "Follow Windows motion preferences", c.Motion, v => c.Motion = v);
                Num("System sample interval (seconds)", c.Refresh, 1, 15, v => c.Refresh = v);
                break;
            case "Startup":
                Flag("Launch at sign-in", "Start your saved desktop automatically for this user", c.Startup, v => c.Startup = v);
                break;
            case "Backup":
                Add(T("Profiles include notes and local application paths. Import only your own trusted profiles. Startup, audio capture, wallpaper changes and automatic tiling are disabled on import."), Btn("Export profile", () => Export(false)), Btn("Import profile", () => Import(false)), Btn("Load previous profile", () => { db.Edit = Store.Decode(db.Read("undo") ?? Store.Encode(new())); Draw(); }), Btn("Load defaults", () => { db.Edit = new(); Draw(); }));
                break;
            case "Notifications":
                Add(T("Windows manages notification history and Do Not Disturb. Press Win + N for the Windows 11 notification center."), Btn("Notification preferences", () => Go("ms-settings:notifications")), Btn("Focus", () => Go("ms-settings:quiethours")));
                break;
            case "Advanced":
                Add(T("Safe mode opens settings with desktop modules off. Exit the running instance before using Lunos.exe --safe."), Btn("Open local data", () => Go(Store.Root)), Btn("Control center", shell.Controls));
                break;
            case "About":
                Add(Sub("Lunos    1.0.0 preview"), T("Your desktop. Your universe.\n\nNative Windows x64   /   .NET 10   /   WPF\nLocal profiles stored with SQLite.\n\nExplorer remains running. Closing settings while active leaves Lunos in the tray."));
                break;
        }
    }
    public string[] Pages => names;
}
