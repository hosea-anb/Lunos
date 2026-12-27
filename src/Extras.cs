using NAudio.CoreAudioApi;
using NAudio.Wave;
using Windows.Media.Control;
using System.Text.RegularExpressions;
using System.Globalization;
namespace Lunos;

partial class Shell
{
    WasapiLoopbackCapture capture;
    volatile float level;
    void StartSound()
    {
        try
        {
            capture = new();
            capture.DataAvailable += (_, e) => { float max = 0; for (int i = 0; i + 3 < e.BytesRecorded; i += 4) { float x = Math.Abs(BitConverter.ToSingle(e.Buffer, i)); if (float.IsFinite(x)) max = Math.Max(x, max); } level = Math.Min(1, max); };
            capture.StartRecording();
        }
        catch { StopSound(); db.Status = "Unable to access the playback device"; }
    }
    void StopSound()
    {
        capture?.StopRecording();
        capture?.Dispose();
        capture = null;
    }
    void Widgets(F.Screen screen)
    {
        double scale = Native.Scale(screen);
        var area = screen.WorkingArea;
        double next = 90;
        void Widget(string name, FrameworkElement body)
        {
            string key = screen.DeviceName + name;
            var view = Box(body, "card", 15);
            view.Width = 248;
            view.LayoutTransform = new ScaleTransform(c.WidgetSize / 100d, c.WidgetSize / 100d);
            var w = Surface(view, 16, false);
            var pos = c.Points.GetValueOrDefault(key, [30, next]);
            if (c.Locked)
                return;
            w.Cursor = Cursors.SizeAll;
            ShowSurface(w, screen, (x, y) => (Math.Clamp(pos[0] * scale, 0, Math.Max(0, area.Width - x)), Math.Clamp(pos[1] * scale, 0, Math.Max(0, area.Height - y))), true);
            next += w.ActualHeight + 14;
            w.MouseLeftButtonDown += (_, e) => { if (e.LeftButton != MouseButtonState.Pressed) return; w.DragMove(); var h = new WindowInteropHelper(w).Handle; var rect = Native.Bounds(h); pos[0] = (rect.X - area.X) / scale; pos[1] = (rect.Y - area.Y) / scale; c.Points[key] = db.Edit.Points[key] = pos; db.Save(); Native.SetWindowPos(h, 1, 0, 0, 0, 0, 19); };
        }
        if (c.Analog)
        {
            var face = new Canvas { Width = 150, Height = 150 };
            for (int i = 0; i < 12; i++)
            {
                var dot = new Border { Width = 5, Height = 5, CornerRadius = new(3), Background = B("muted") };
                Canvas.SetLeft(dot, 72 + 67 * Math.Sin(i * Math.PI / 6));
                Canvas.SetTop(dot, 72 - 67 * Math.Cos(i * Math.PI / 6));
                face.Children.Add(dot);
            }
            RotateTransform Hand(double len, string color, double thick)
            {
                var turn = new RotateTransform(0, 75, 75);
                face.Children.Add(new System.Windows.Shapes.Line { X1 = 75, Y1 = 75, X2 = 75, Y2 = 75 - len, Stroke = B(color), StrokeThickness = thick, StrokeEndLineCap = PenLineCap.Round, RenderTransform = turn });
                return turn;
            }
            var hr = Hand(37, "ink", 6);
            var min = Hand(56, "accent", 4);
            refresh.Add(() => { var now = DateTime.Now; hr.Angle = now.Hour * 30 + now.Minute * .5; min.Angle = now.Minute * 6; });
            Widget("analog", face);
        }
        if (c.Battery)
        {
            var label = T("", 15, "ink", true);
            refresh.Add(() => { var b = Native.Battery(); label.Text = b == "" ? "No battery detected" : F.SystemInformation.PowerStatus.PowerLineStatus + b; });
            Widget("battery", label);
        }
        if (c.SpeedMeter)
        {
            var label = T("", 15, "accent", true);
            long down = -1, up = 0;
            var elapsed = Stopwatch.StartNew();
            refresh.Add(() => { try { var n = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up && x.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback).Select(x => x.GetIPStatistics()).ToArray(); long a = n.Sum(v => v.BytesReceived), b = n.Sum(v => v.BytesSent); var dt = Math.Max(.01, elapsed.Elapsed.TotalSeconds) * 1024; label.Text = down < 0 ? "Measuring traffic…" : $"↓ {Math.Max(0, a - down) / dt:0}    ↑ {Math.Max(0, b - up) / dt:0} KiB/s"; down = a; up = b; elapsed.Restart(); } catch { label.Text = "Network unavailable"; } });
            Widget("traffic", label);
        }
        if (c.Todo)
        {
            var box = V(T("TO DO", 11, "accent", true));
            void Fill()
            {
                box.Children.RemoveRange(1, box.Children.Count - 1);
                var tasks = c.Tasks.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
                foreach (var task in tasks.Take(6))
                    box.Children.Add(Btn("○    " + task, () => { tasks.Remove(task); db.Edit.Tasks = c.Tasks = string.Join(" | ", tasks); db.Save(); Fill(); }));
                if (tasks.Count == 0)
                    box.Children.Add(Btn("Add tasks", () => Panel.Open("Widgets")));
            }
            Fill();
            Widget("todo", box);
        }
        if (c.Clock)
        {
            var time = T("", 45, "accent", true);
            var date = T("", 15);
            refresh.Add(() => { time.Text = DateTime.Now.ToString("HH:mm"); date.Text = DateTime.Now.ToString("dddd, MMMM d"); });
            Widget("clock", V(time, date));
        }
        if (c.Monitor)
        {
            var info = T("", 15, "ink", true);
            var storage = T("", 13, "muted");
            var graph = new System.Windows.Shapes.Polyline { Width = 208, Height = 42, Stroke = B("accent"), StrokeThickness = 2 };
            var points = new Queue<double>();
            refresh.Add(() => { info.Text = Native.Stats; var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)); storage.Text = $"{d.AvailableFreeSpace / 1073741824} GB free on {d.Name}"; points.Enqueue(Native.Cpu); if (points.Count > 52) points.Dequeue(); graph.Points = new PointCollection(points.Select((x, i) => new Point(i * 4, 40 - .38 * x))); });
            Widget("system", V(info, graph, storage));
        }
        if (c.Note)
            Widget("note", V(T("NOTES", 11, "accent", true), T(c.Memo, 16), Btn("Edit", () => Panel.Open("Widgets"))));
        if (c.Timer)
        {
            var watch = new Stopwatch();
            var label = T("", 34, "accent", true);
            Button toggle = null;
            toggle = Btn("Start", () => { if (watch.IsRunning) watch.Stop(); else watch.Start(); toggle.Content = watch.IsRunning ? "Pause" : "Resume"; });
            Window holder = null;
            var timer = Every(1, () => { var remaining = TimeSpan.FromMinutes(c.Minutes) - watch.Elapsed; if (remaining <= TimeSpan.Zero) { watch.Reset(); toggle.Content = "Start"; tray.ShowBalloonTip(3000, "Lunos", "Focus session complete.", F.ToolTipIcon.Info); } label.Text = remaining.ToString(@"hh\:mm\:ss"); });
            Widget("focus", V(label, H(toggle, Btn("Reset", () => { watch.Reset(); toggle.Content = "Start"; }))));
            holder = surfaces.Last();
            holder.Closed += (_, _) => timer.Stop();
        }
        if (c.Music)
            Widget("music", Media());
        if (c.Wave && capture != null)
        {
            var bars = H();
            var values = Enumerable.Range(0, 26).Select(_ => new Border { Width = 5, CornerRadius = new(3), Margin = new(1.5), Background = B("accent"), VerticalAlignment = VerticalAlignment.Center }).ToArray();
            foreach (var b in values)
                bars.Children.Add(b);
            bars.Height = 62;
            var timer = Every(c.Economy ? .2 : .065, () => { for (int i = 0; i < 25; i++) values[i].Height = double.IsNaN(values[i + 1].Height) ? 3 : values[i + 1].Height; values[25].Height = 3 + 58 * Math.Sqrt(level); });
            Widget("wave", bars);
            surfaces.Last().Closed += (_, _) => timer.Stop();
        }
    }
    StackPanel Media()
    {
        var title = T("No active media", 15, "ink", true);
        title.MaxWidth = 260;
        title.MaxHeight = 46;
        var artist = T("", 12, "muted");
        artist.MaxHeight = 24;
        GlobalSystemMediaTransportControlsSession session = null;
        GlobalSystemMediaTransportControlsSessionManager mgr = null;
        var p = V(title, artist, H(Mini(I("\uE892"), async () => { if (session != null) await session.TrySkipPreviousAsync(); }, "Previous"), Mini(I("\uE768"), async () => { if (session != null) await session.TryTogglePlayPauseAsync(); }, "Play or pause"), Mini(I("\uE893"), async () => { if (session != null) await session.TrySkipNextAsync(); }, "Next")));
        bool busy = false;
        async void Update()
        {
            if (busy)
                return;
            busy = true;
            try
            {
                mgr ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                session = mgr.GetCurrentSession();
                if (session != null)
                {
                    var props = await session.TryGetMediaPropertiesAsync();
                    title.Text = props.Title;
                    artist.Text = props.Artist;
                }
                else
                {
                    title.Text = "No active media";
                    artist.Text = "";
                }
            }
            catch { title.Text = "Media unavailable"; }
            finally { busy = false; }
        }
        p.Loaded += (_, _) => { Update(); var t = Every(4, Update); p.Unloaded += (_, _) => t.Stop(); };
        return p;
    }
    public void Controls()
    {
        var root = V(Pair(T("Control center", 21, "ink", true), Mini(I("\uE713"), () => Panel.Open("Dashboard"), "Settings")));
        root.Width = 340;
        root.Margin = new(18);
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new(0, 12, 0, 8) };
        foreach (var (name, uri) in new[] { ("Wi-Fi", "network-wifi"), ("Bluetooth", "bluetooth"), ("Brightness", "display"), ("Night light", "nightlight"), ("Audio devices", "sound"), ("Microphone", "privacy-microphone"), ("Notifications", "notifications"), ("Power mode", "powersleep") })
            grid.Children.Add(Btn(name, () => Go("ms-settings:" + uri)));
        root.Children.Add(grid);
        try
        {
            using var devices = new MMDeviceEnumerator();
            var device = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var slider = new Slider { Value = device.AudioEndpointVolume.MasterVolumeLevelScalar * 100, Minimum = 0, Maximum = 100, Margin = new(6, 12, 6, 15) };
            slider.ValueChanged += (_, _) => Guard(() => device.AudioEndpointVolume.MasterVolumeLevelScalar = (float)slider.Value / 100);
            slider.Unloaded += (_, _) => device.Dispose();
            root.Children.Add(T(device.FriendlyName, 13, "muted"));
            root.Children.Add(slider);
        }
        catch { root.Children.Add(Btn("Windows volume mixer", () => Go("ms-settings:apps-volume"))); }
        root.Children.Add(Box(Media(), "chip"));
        root.Children.Add(H(Btn("Lock PC", () => { if (Ask("Lock this PC now?")) Native.LockWorkStation(); }), Btn("Exit Lunos", App.ExitNow)));
        Pop(new ScrollViewer { Content = root, MaxHeight = SystemParameters.WorkArea.Height - 100, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    }
    record Result(string Name, Action Run, string Path = "");
    static int Rank(string s, string q)
    {
        s = s.ToLowerInvariant();
        q = q.ToLowerInvariant();
        if (s.StartsWith(q))
            return 0;
        if (s.Contains(q))
            return 1;
        int i = 0;
        foreach (var x in s)
            if (x == q[i] && ++i == q.Length)
                return 2;
        return 3;
    }
    static IEnumerable<string> Index()
    {
        foreach (var place in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.DesktopDirectory })
        {
            var root = Environment.GetFolderPath(place);
            if (Directory.Exists(root))
                foreach (var file in Directory.EnumerateFiles(root, "*.lnk", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }))
                    yield return file;
        }
    }
    public static string Calculate(string q)
    {
        if (q.Length > 110)
            return null;
        try
        {
            var m = Regex.Match(q, @"^([\d.]+)\s*(km|mi|kg|lb|cm|in|c|f)\s+to\s+(km|mi|kg|lb|cm|in|c|f)$", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                double x = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                double val = (m.Groups[2].Value + m.Groups[3].Value).ToLowerInvariant() switch
                {
                    "kmmi" => x / 1.609344,
                    "mikm" => x * 1.609344,
                    "kglb" => x / .45359237,
                    "lbkg" => x * .45359237,
                    "cmin" => x / 2.54,
                    "incm" => x * 2.54,
                    "cf" => x * 1.8 + 32,
                    "fc" => (x - 32) / 1.8,
                    _ => double.NaN
                };
                return double.IsFinite(val) ? $"{val:0.####} {m.Groups[3].Value}" : null;
            }
            if (Regex.IsMatch(q, @"^[0-9+*/(). %\-]+$") && q.Any(char.IsDigit))
                return new System.Data.DataTable().Compute(q, null).ToString();
        }
        catch { }
        return null;
    }
    public async void Launch()
    {
        var field = new TextBox { FontSize = 20, MaxLength = 160 };
        var results = V();
        var content = V(T("  SEARCH APPS, THEMES AND SETTINGS", 11, "accent", true), field, results);
        content.Width = Math.Min(560, SystemParameters.WorkArea.Width - 64);
        content.Margin = new(14);
        results.Height = 370;
        var win = Pop(content, true);
        field.Focus();
        int selected = 0;
        var apps = new List<Result>();
        var found = new List<Result>();
        var buttons = new List<Button>();
        foreach (var p in c.Pins.Where(File.Exists))
            apps.Add(new(Path.GetFileNameWithoutExtension(p), () => Go(p), p));
        foreach (var n in Panel.Pages)
            apps.Add(new(n, () => Panel.Open(n)));
        apps.Add(new("File Explorer", () => Go("explorer.exe")));
        apps.Add(new("Control center", Controls));
        apps.Add(new("Window switcher", SwitchWindows));
        apps.Add(new("Home panel", Home));
        apps.Add(new("Windows tray", OpenTray));
        for (int i = 0; i < c.Names.Length; i++)
        {
            int j = i;
            apps.Add(new($"Workspace {i + 1}   {c.Names[i]}", () => Wm.Switch(j)));
        }
        foreach (var t in db.Edit.Themes)
            apps.Add(new("Theme   " + t.Name, () => { db.Edit.Theme = db.Edit.Themes.IndexOf(t); Panel.Open("Themes"); }));
        apps.Add(new("Lock PC", () => { if (Ask("Lock this PC?")) Native.LockWorkStation(); }));
        void Run(Result r)
        {
            win.Close();
            db.Write("recent", r.Name);
            Guard(r.Run);
        }
        void Select()
        {
            for (int i = 0; i < buttons.Count; i++)
                buttons[i].Background = i == selected ? B("tint") : Brushes.Transparent;
        }
        void Filter()
        {
            selected = 0;
            results.Children.Clear();
            buttons.Clear();
            string q = field.Text.Trim().TrimStart('>').Trim();
            var recent = db.Read("recent");
            found = apps.DistinctBy(r => r.Name).Where(r => Rank(r.Name, q) < 3).OrderBy(r => Rank(r.Name, q)).ThenByDescending(r => r.Name == recent).Take(q == "" ? 8 : 6).ToList();
            if (q != "")
            {
                var answer = Calculate(q);
                if (answer != null)
                    found.Insert(0, new("Copy result    " + answer, () => Clipboard.SetText(answer)));
                found.Add(new("Search files    " + q, () => Go("search-ms:query=" + Uri.EscapeDataString(q))));
                if (found.Count < 8)
                    found.Add(new("Search web    " + q, () => Go("https://www.google.com/search?q=" + Uri.EscapeDataString(q))));
            }
            foreach (var r in found)
            {
                var label = T("    " + r.Name, 15);
                label.TextWrapping = TextWrapping.NoWrap;
                label.TextTrimming = TextTrimming.CharacterEllipsis;
                label.MaxWidth = content.Width - 72;
                var b = Btn(H(r.Path == "" ? (UIElement)I("\uE8A7", 18, "accent") : IconFor(r.Path, 22), label), () => Run(r));
                b.Height = 39;
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                buttons.Add(b);
                results.Children.Add(b);
            }
            Select();
        }
        field.TextChanged += (_, _) => Filter();
        field.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { Guard(() => Run(found[selected])); e.Handled = true; } else if (e.Key is Key.Up or Key.Down) { selected = (selected + (e.Key == Key.Up ? -1 : 1) + found.Count) % found.Count; Select(); e.Handled = true; } };
        Filter();
        try
        {
            var files = await Task.Run(() => Index().ToArray());
            if (!win.IsVisible)
                return;
            foreach (var path in files)
                apps.Add(new(Path.GetFileNameWithoutExtension(path), () => Go(path), path));
            Filter();
        }
        catch (IOException) { }
    }
}
