using System.Runtime.InteropServices;
using Microsoft.Win32;
namespace Lunos;

public partial class App : Application
{
    static Shell host;
    System.Threading.Mutex mutex;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Length == 2 && e.Args[0] == "--test")
        {
            Tests.Run(e.Args.Last());
            Shutdown();
            return;
        }
        mutex = new(true, @"Local\LunosDesktop_v1", out bool first);
        if (!first)
        {
            MessageBox.Show("Lunos is already running. Open Settings from its tray icon.");
            Shutdown();
            return;
        }
        try
        {
            var db = new Store(Store.Root);
            host = new Shell(db);
            DispatcherUnhandledException += (_, args) => { args.Handled = true; Guard(() => File.AppendAllText(Path.Combine(Store.Root, "errors.log"), DateTime.Now + " " + args.Exception + "\n")); Guard(host.Stop); db.Status = "Shell stopped   /   " + args.Exception.Message; host.Panel.Show(); };
            SessionEnding += (_, _) => Guard(host.Stop);
            host.Panel = new Settings(db, host);
            MainWindow = host.Panel;
            bool recovering = db.Read("live") == "1";
            if (recovering)
            {
                host.Recover();
                db.Status = "Previous session interrupted. Check your settings before applying.";
            }
            host.Panel.Show();
            host.Attach();
            if (e.Args.Contains("--try") && !recovering && !e.Args.Contains("--safe"))
            {

                host.Live = true;
                host.RenderTrial();
                db.Status = "Trial mode   /   No hotkeys, startup or wallpaper changes";
            }
            else if (e.Args.Contains("--startup") && !recovering && !e.Args.Contains("--safe") && db.Saved.Startup)
            {
                host.Start();
                host.Panel.Hide();
            }
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Lunos could not start"); ExitNow(); }
    }
    public static void ExitNow()
    {
        if (host != null)
        {
            Guard(host.Stop);
            host.Dispose();
            if (host.Panel != null)
                host.Panel.Exiting = true;
        }
        Current.Shutdown();
    }
}
partial class Shell
{
    readonly Store db;
    Config trial;
    Config c => trial ?? db.Saved;
    public Settings Panel;
    public Manager Wm = new();
    public bool Live; internal bool Testing;
    nint handle;
    F.NotifyIcon tray;
    List<Window> surfaces = new();
    List<Action> refresh = new();
    DispatcherTimer clock, edge, rotation;
    Dictionary<int, Action> shortcuts = new();
    Window popup;
    public Shell(Store store)
    {
        db = store;
        Native.Measure();
    }
    public void Attach()
    {
        handle = new WindowInteropHelper(Panel).Handle;
        HwndSource.FromHwnd(handle).AddHook(Hook);
        tray = new F.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath), Text = "Lunos", Visible = true, ContextMenuStrip = new() };
        tray.DoubleClick += (_, _) => Panel.Open("Dashboard");
        void Item(string name, Action a) => tray.ContextMenuStrip.Items.Add(name, null, (_, _) => Guard(a));
        Item("Settings", () => Panel.Open("Dashboard"));
        Item("Home", Home);
        Item("Windows", SwitchWindows);
        Item("Search", Launch);
        Item("Control center", Controls);
        Item("Stop desktop modules", () => { Stop(); Panel.Open("Dashboard"); });
        Item("Exit Lunos", App.ExitNow);
        SystemEvents.DisplaySettingsChanged += Displays;
    }
    void Displays(object sender, EventArgs e) => Panel.Dispatcher.InvokeAsync(() => { if (Live) Render(); });
    public void Dispose()
    {
        SystemEvents.DisplaySettingsChanged -= Displays;
        tray?.Dispose();
    }
    nint Hook(nint hwnd, int msg, nint id, nint param, ref bool handled)
    {
        if (msg == 0x312 && shortcuts.TryGetValue((int)id, out var action))
        {
            handled = true;
            Panel.Dispatcher.InvokeAsync(() => Guard(action));
        }
        return 0;
    }
    public static void Startup(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
        if (enabled)
            key.SetValue("Lunos", "\"" + Environment.ProcessPath + "\" --startup");
        else
            key?.DeleteValue("Lunos", false);
    }
    public void Start()
    {
        db.Write("live", "1");
        Live = true;
        db.Status = "Desktop active   /   Alt + " + c.Key + " to search";
        if (c.ChangeWall)
        {
            var path = Path.Combine(Store.Root, "landscape.png");
            SaveImage(Art.Picture(c.Wallpaper), path);
            var old = Native.Wall();
            if (old != "" && File.Exists(old))
            {
                db.Write("wall", old);
                Native.SetWall(path);
                if (c.Rotate)
                {
                    int i = 0;
                    var list = c.Playlist.Count > 0 ? c.Playlist.ToArray() : Art.Names;
                    rotation = Every(c.Period * 60, () => { if (!string.Equals(Native.Wall(), path, StringComparison.OrdinalIgnoreCase)) { rotation.Stop(); return; } string file = list[i++ % list.Length]; if (Art.Names.Contains(file) || File.Exists(file)) { SaveImage(Art.Picture(file), path); Native.SetWall(path); } });
                }
            }
            else
                db.Status = "Wallpaper skipped   /   No restorable image";
        }
        Startup(c.Startup);
        var conflicts = new List<string>();
        int seq = 1;
        void Bind(Key key, uint mod, Action callback)
        {
            int id = seq++;
            if (Native.RegisterHotKey(handle, id, mod | 0x4000, (uint)KeyInterop.VirtualKeyFromKey(key)))
                shortcuts[id] = callback;
            else
                conflicts.Add(key.ToString());
        }
        Bind(Enum.Parse<Key>(c.EscapeKey), 3, App.ExitNow);
        Bind(Enum.Parse<Key>(c.Key), 1, Launch);
        Bind(Key.W, 3, SwitchWindows);
        Bind(Key.D, 3, Home);
        Bind(Key.A, 3, Controls);
        if (c.Auto)
        {
            for (int i = 0; i < 5; i++)
            {
                int j = i;
                Bind(Key.D1 + i, 1, () => Wm.Switch(j));
                Bind(Key.D1 + i, 5, () => Wm.Assign(Wm.Last, j));
            }
            foreach (var (k, x, y) in new[] { (Key.H, -1, 0), (Key.J, 0, 1), (Key.K, 0, -1), (Key.L, 1, 0) })
            {
                Bind(k, 1, () => Wm.Direction(x, y, false));
                Bind(k, 5, () => Wm.Direction(x, y, true));
                Bind(k, 3, () => Wm.Resize(x, y));
            }
            Bind(Key.Return, 1, () => Go(Path.Combine(Environment.SystemDirectory, "cmd.exe")));
            Bind(Key.Q, 1, () => { if (Wm.Last is Win w && Native.Same(w) && Ask("Request close for " + w.Title + "?")) Native.PostMessageW(w.Id, 16, 0, 0); });
            Bind(Key.F, 1, () => { if (Wm.Last is Win w) { if (!Wm.floating.Add(w.Id)) Wm.floating.Remove(w.Id); Wm.Tile(c); } });
            Bind(Key.M, 1, () => { var temp = c.Copy(); temp.Layout = "Monocle"; Wm.Tile(temp); });
        }
        if (conflicts.Count > 0)
            db.Status = "Shortcut conflict   /   " + string.Join(", ", conflicts) + "   •   See Shortcuts";
        Render();
    }
    public void Recover()
    {
        var path = db.Read("wall");
        if (!string.IsNullOrEmpty(path) && File.Exists(path) && string.Equals(Native.Wall(), Path.Combine(Store.Root, "landscape.png"), StringComparison.OrdinalIgnoreCase))
            Native.SetWall(path);
        db.Write("wall", "");
        db.Write("live", "0");
    }
    void Clear()
    {
        clock?.Stop();
        edge?.Stop();
        StopSound();
        popup?.Close();
        foreach (var w in surfaces)
            w.Close();
        surfaces.Clear();
        refresh.Clear();
        edges.Clear();
    }
    public void Stop()
    {
        foreach (var k in shortcuts.Keys)
            Native.UnregisterHotKey(handle, k);
        shortcuts.Clear();
        rotation?.Stop();
        Clear();
        Wm.Restore();
        if (Live)
        {
            Live = false;
            if (trial == null)
                Recover();
            trial = null;
        }
        db.Status = "Preview mode   /   Desktop modules stopped";
    }
    List<Action> edges = new();
    public void RenderTrial()
    {
        trial = db.Saved.Copy();
        trial.Auto = trial.Wave = trial.ChangeWall = false;
        Render();
    }
    void Render()
    {
        Clear();
        Skin(c.Current);
        Wm.Poll(c);
        if (c.Wave)
            StartSound();
        var target = F.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == c.Screen) ?? F.Screen.PrimaryScreen;
        foreach (var s in F.Screen.AllScreens.Where(s => c.All || s.DeviceName == target.DeviceName))
        {
            if (c.Bar)
                Bar(s);
            if (c.Dock)
                Dock(s);
            Widgets(s);
        }
        void Pulse()
        {
            Native.Measure();
            Wm.Poll(c);
            foreach (var a in refresh)
                a();
        }
        Pulse();
        clock = Every(c.Economy ? Math.Max(5, c.Refresh) : c.Seconds ? 1 : c.Refresh, Pulse);
        if (edges.Count > 0)
            edge = Every(c.Economy ? .6 : .18, () => { foreach (var a in edges) a(); });
    }
    Window Surface(UIElement content, double radius = 16, bool top = true)
    {
        var frame = Box(content, "card", 0, radius);
        frame.Margin = new(0);
        frame.Background = new SolidColorBrush(C(c.Current.Surface)) { Opacity = c.Opacity / 100d };
        frame.BorderBrush = new SolidColorBrush(C(c.Current.Text)) { Opacity = .12 };
        frame.BorderThickness = new(1);
        var w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = top, SizeToContent = SizeToContent.WidthAndHeight, Content = frame, Title = "Lunos", Left = -20000, Top = -20000 };
        return w;
    }
    void Place(Window w, F.Screen s, Func<double, double, (double x, double y)> location, bool bottom = false)
    {
        var a = s.WorkingArea;
        var h = new WindowInteropHelper(w).Handle;
        double scale = Native.Scale(s);
        var (x, y) = location(w.ActualWidth * scale, w.ActualHeight * scale);
        Native.SetWindowPos(h, bottom ? 1 : 0, a.X + (int)x, a.Y + (int)y, 0, 0, bottom ? 17 : 21);
    }
    void ShowSurface(Window w, F.Screen s, Func<double, double, (double, double)> loc, bool widget = false)
    {
        surfaces.Add(w);
        if (Testing)
        {
            new WindowInteropHelper(w).EnsureHandle();
            var child = (FrameworkElement)w.Content;
            child.Measure(new Size(1600, 900));
            child.Arrange(new Rect(child.DesiredSize));
            return;
        }
        w.Show();
        w.UpdateLayout();
        Place(w, s, loc, widget);
        w.SizeChanged += (_, _) => Place(w, s, loc, widget);
        Fade(w, c);
        if (!widget)
            refresh.Add(() => { var fg = Native.GetForegroundWindow(); w.Visibility = Native.Full(fg) && F.Screen.FromHandle(fg).DeviceName == s.DeviceName ? Visibility.Hidden : Visibility.Visible; });
    }
    public Window Pop(UIElement body, bool middle = false)
    {
        popup?.Close();
        var w = Surface(body, 20);
        popup = w;
        w.ShowActivated = true;
        w.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); };
        w.Closed += (_, _) => { if (popup == w) popup = null; };
        w.Deactivated += (_, _) => w.Dispatcher.InvokeAsync(() => { if (w.IsVisible && !w.IsActive) w.Close(); });
        var s = F.Screen.FromPoint(F.Cursor.Position);
        w.Show();
        Place(w, s, (x, y) => middle ? ((s.WorkingArea.Width - x) / 2, (s.WorkingArea.Height - y) / 2) : (s.WorkingArea.Width - x - 18, 70 * Native.Scale(s)));
        w.Activate();
        Fade(w, c);
        return w;
    }
    Button Mini(object label, Action a, string tip)
    {
        var b = Btn(label, a, false, tip);
        b.Padding = new(7, 3, 7, 3);
        b.Margin = new(1);
        b.Background = Brushes.Transparent;
        return b;
    }
    void Bar(F.Screen s)
    {
        var stack = H();
        stack.Height = c.Height;
        stack.Margin = new(8, 0, 8, 0);
        stack.Children.Add(Mini(new Image { Source = Panel.Icon, Width = 24 }, Home, "Home"));
        stack.Children.Add(Mini(I("\uE721"), Launch, "Search apps"));
        stack.Children.Add(Mini(I("\uE7C4"), SwitchWindows, "Switch windows"));
        var title = T("", 13);
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.MaxWidth = Math.Min(280, s.WorkingArea.Width / Native.Scale(s) * .19);
        var time = T("", 14, "ink", true);
        var stats = T("", 12, "accent", true);
        var net = I("\uE774");
        var power = H(I("\uE7E8"), T(""));
        refresh.Add(() => { time.Text = DateTime.Now.ToString(c.Seconds ? "ddd   d MMM    HH:mm:ss" : "ddd   d MMM    HH:mm"); stats.Text = Native.Stats; title.Text = Wm.Last?.Title ?? "Desktop"; net.Opacity = System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable() ? 1 : .4; ((TextBlock)power.Children[1]).Text = Native.Battery(); });
        foreach (var mod in c.Modules.Split(',').Distinct())
            switch (mod)
            {
                case "Workspaces":
                    for (int i = 0; i < 5; i++)
                    {
                        int j = i;
                        var b = Mini((j + 1).ToString(), () => Wm.Switch(j), c.Names[i]);
                        refresh.Add(() => { b.Background = B(j == Wm.Space ? "accent" : "card"); b.Foreground = B(j == Wm.Space ? "on" : "ink"); });
                        stack.Children.Add(b);
                    }
                    break;
                case "Title":
                    stack.Children.Add(title);
                    break;
                case "Clock":
                    stack.Children.Add(Mini(time, () => Pop(new Calendar { Margin = new(15) }), "Calendar"));
                    break;
                case "Stats":
                    stack.Children.Add(Mini(stats, () => Go("taskmgr.exe"), "Task Manager"));
                    break;
                case "Network":
                    stack.Children.Add(Mini(net, () => Go("ms-settings:network"), "Network"));
                    break;
                case "Audio":
                    stack.Children.Add(Mini(I("\uE767"), () => Go("ms-settings:apps-volume"), "Volume mixer"));
                    break;
                case "Power":
                    stack.Children.Add(Mini(power, Controls, "Control center"));
                    break;
            }
        stack.Children.Add(Mini(I("\uE70E"), OpenTray, "Show Windows tray icons"));
        stack.Children.Add(Mini(I("\uE713"), () => Panel.Open("Dashboard"), "Settings"));
        var view = new Viewbox { Child = stack, StretchDirection = StretchDirection.DownOnly, MaxWidth = s.WorkingArea.Width / Native.Scale(s) - 24 };
        var win = Surface(view);
        ShowSurface(win, s, (x, y) => ((s.WorkingArea.Width - x) / 2, 10 * Native.Scale(s)));
    }
    Dictionary<string, ImageSource> icons = new();
    Image IconFor(string path, int size)
    {
        if (!icons.TryGetValue(path, out var im))
        {
            try
            {
                using var ico = System.Drawing.Icon.ExtractAssociatedIcon(path);
                im = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                im.Freeze();
            }
            catch { im = Panel.Icon; }
            icons[path] = im;
        }
        return new Image { Source = im, Width = size, Height = size };
    }
    void Dock(F.Screen s)
    {
        bool horizontal = c.Edge == "Bottom";
        var area = s.WorkingArea;
        double scale = Native.Scale(s);
        var items = Stack(horizontal);
        items.Margin = new(9);
        var wrap = new Viewbox { Child = items, StretchDirection = StretchDirection.DownOnly, MaxWidth = area.Width / scale - 24, MaxHeight = area.Height / scale - 24 };
        var w = Surface(wrap, 22);
        string stamp = "";
        string dragging = null;
        void Fill()
        {
            var wins = c.Running ? Wm.Windows.Where(v => F.Screen.FromHandle(v.Id).DeviceName == s.DeviceName).OrderBy(v => v.Id).ToArray() : [];
            string next = string.Join("|", c.Pins) + ":" + string.Join(",", wins.Select(v => v.Id)) + Wm.Last?.Id;
            if (next == stamp || w.IsMouseOver)
                return;
            stamp = next;
            items.Children.Clear();
            void AddIcon(UIElement image, string tip, Action a, string path = null, Win target = null)
            {
                var b = Mini(image, a, tip);
                b.Padding = new(5);
                b.RenderTransformOrigin = new(.5, .5);
                var scaleT = new ScaleTransform();
                b.RenderTransform = scaleT;
                void Scale(double to)
                {
                    if (c.Motion && !c.Economy && SystemParameters.ClientAreaAnimation)
                    {
                        var anim = new System.Windows.Media.Animation.DoubleAnimation(to, TimeSpan.FromMilliseconds(120));
                        scaleT.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                        scaleT.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
                    }
                }
                b.MouseEnter += (_, _) => Scale(1.15);
                b.MouseLeave += (_, _) => Scale(1);
                if (target != null)
                    b.Background = B(Wm.Last?.Id == target.Id ? "tint" : "chip");
                if (path != null)
                {
                    var menu = new ContextMenu();
                    void Item(string label, Action act)
                    {
                        var mi = new MenuItem { Header = label };
                        mi.Click += (_, _) => Guard(act);
                        menu.Items.Add(mi);
                    }
                    if (Store.Valid(path))
                    {
                        Item("Open new", () => Go(path));
                        Item(c.Pins.Contains(path) ? "Unpin" : "Pin", () => { if (!c.Pins.Remove(path)) c.Pins.Add(path); db.Edit.Pins = [.. c.Pins]; db.Save(); stamp = ""; });
                        if (c.Pins.Contains(path))
                        {
                            b.AllowDrop = true;
                            Point start = default;
                            b.PreviewMouseLeftButtonDown += (_, e) => start = e.GetPosition(b);
                            b.PreviewMouseMove += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed && dragging == null && (e.GetPosition(b) - start).Length > 6) { dragging = path; DragDrop.DoDragDrop(b, path, DragDropEffects.Move); dragging = null; } };
                            b.Drop += (_, _) => { if (dragging != null) { int i = c.Pins.IndexOf(path); c.Pins.Remove(dragging); c.Pins.Insert(i, dragging); db.Edit.Pins = [.. c.Pins]; db.Save(); stamp = ""; } };
                        }
                    }
                    if (target != null)
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            int j = i;
                            Item("Move to " + c.Names[j], () => Wm.Assign(target, j));
                        }
                        Item("Close window", () => { if (Native.Same(target)) Native.PostMessageW(target.Id, 16, 0, 0); });
                    }
                    b.ContextMenu = menu;
                }
                items.Children.Add(b);
            }
            AddIcon(new Image { Source = Panel.Icon, Width = c.Size }, "Launcher", Launch);
            foreach (var path in c.Pins)
                AddIcon(IconFor(path, c.Size), Path.GetFileNameWithoutExtension(path), () => Go(path), path);
            foreach (var v in wins)
                AddIcon(IconFor(v.Exe, c.Size), v.Title, () => { if (Wm.Last?.Id == v.Id && !Native.IsIconic(v.Id)) Native.ShowWindowAsync(v.Id, 6); else Native.Focus(v); }, v.Exe, v);
            AddIcon(I("\uE7C4", c.Size * .67, "accent"), "Switch windows", SwitchWindows);
            AddIcon(I("\uE713", c.Size * .72, "accent"), "Lunos settings", () => Panel.Open("Dock"));
        }
        Fill();
        refresh.Add(Fill);
        ShowSurface(w, s, (x, y) => horizontal ? ((area.Width - x) / 2, area.Height - y - 14 * scale) : (c.Edge == "Left" ? 14 * scale : area.Width - x - 14 * scale, (area.Height - y) / 2));
        if (c.Hide)
            edges.Add(() => { var p = F.Cursor.Position; bool show = area.Contains(p) && (horizontal ? p.Y >= area.Bottom - (c.Size + 50) * scale : c.Edge == "Left" ? p.X <= area.Left + (c.Size + 50) * scale : p.X >= area.Right - (c.Size + 50) * scale); w.BeginAnimation(UIElement.OpacityProperty, null); w.Opacity = show ? 1 : 0; w.IsHitTestVisible = show; });
    }
}
