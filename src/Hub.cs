using System.Runtime.InteropServices;
using System.Windows.Automation;
namespace Lunos;

partial class Shell
{
    public void Home()
    {
        var now = DateTime.Now;
        var date = T(now.ToString("dddd, MMMM d"), 16, "accent", true);
        var hour = T(now.ToString("HH:mm"), 42, "ink", true);
        var top = Pair(V(date, hour), Mini(I("\uE713", 21), () => Panel.Open("Dashboard"), "Settings"));
        var root = V(top);
        root.Width = 365;
        root.Margin = new(20);
        root.Children.Add(H(Btn("Apps", Launch, true), Btn("Windows", SwitchWindows), Btn("Controls", Controls)));
        var spaces = H();
        for (int i = 0; i < c.Names.Length; i++)
        {
            int n = i;
            spaces.Children.Add(Btn((i + 1).ToString(), () => { popup?.Close(); Wm.Switch(n); }, i == Wm.Space, c.Names[i]));
        }
        if (Live)
            root.Children.Add(Box(V(T("WORKSPACES   /   " + c.Names[Wm.Space], 12, "muted", true), spaces), "chip"));
        var stats = T(Native.Stats, 15, "ink", true);
        root.Children.Add(Box(Pair(stats, Btn("Details", () => Go("taskmgr.exe"))), "tint"));
        root.Children.Add(Box(Media(), "chip"));
        var list = V(Pair(T("Today", 17, "ink", true), Btn("Edit", () => Panel.Open("Widgets"))));
        if (c.Memo.Length > 0)
            list.Children.Add(T(c.Memo, 14, "muted"));
        foreach (var line in c.Tasks.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Take(5))
            list.Children.Add(T("•   " + line));
        if (list.Children.Count == 1)
            list.Children.Add(T("Add a note or a checklist from Widgets.", 14, "muted"));
        root.Children.Add(Box(list, "chip"));
        root.Children.Add(H(Btn("Tray icons", OpenTray), Btn("Calendar", () => Pop(new Calendar { Margin = new(12) }))));
        if (Testing)
        {
            var frame = Box(root, "card", 0, 20);
            frame.Measure(new Size(420, 1000));
            frame.Arrange(new Rect(frame.DesiredSize));
            frame.UpdateLayout();
            var canvas = new RenderTargetBitmap(420, (int)frame.ActualHeight + 12, 96, 96, PixelFormats.Pbgra32);
            canvas.Render(frame);
            SaveImage(canvas, Path.Combine(Path.GetDirectoryName(db.PathDb), "Home.png"));
            return;
        }
        var win = Pop(new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = SystemParameters.WorkArea.Height - 100 });
        var timer = Every(3, () => { hour.Text = DateTime.Now.ToString("HH:mm"); date.Text = DateTime.Now.ToString("dddd, MMMM d"); stats.Text = Native.Stats; });
        win.Closed += (_, _) => timer.Stop();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint FindWindow(string className, string title);

    public async void OpenTray()
    {
        popup?.Close();
        // Ask Explorer to show its own overflow menu. Never enumerate private tray memory.
        bool opened = await Task.Run(() =>
        {
            try
            {
                nint taskbar = FindWindow("Shell_TrayWnd", null);
                if (taskbar == 0)
                    return false;
                var bar = AutomationElement.FromHandle(taskbar);
                var button = bar.FindFirst(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.ChevronIconView"));
                if (button != null && button.Current.ClassName == "SystemTray.ChevronIconView" &&
                   button.TryGetCurrentPattern(InvokePattern.Pattern, out var obj))
                {
                    ((InvokePattern)obj).Invoke();
                    return true;
                }
            }
            catch (Exception e) when (e is COMException or InvalidOperationException or ElementNotAvailableException or ArgumentException) { }
            return false;
        });
        if (!opened)
            Guard(() => Go("ms-settings:taskbar"));
    }

    // Live previews are owned by DWM. No pixels are saved to disk.
    [StructLayout(LayoutKind.Sequential)]
    struct Thumbnail
    {
        public uint Flags;
        public int Left, Top, Right, Bottom;
        public int SourceLeft, SourceTop, SourceRight, SourceBottom;
        public byte Opacity;
        public int Visible, ClientOnly;
    }
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(nint dest, nint source, out nint thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(nint thumb, ref Thumbnail props);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(nint thumb);

    internal static List<Win> FilterWindows(IEnumerable<Win> windows, string query) => windows.Where(v =>
        v.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        Path.GetFileNameWithoutExtension(v.Exe).Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

    public void SwitchWindows()
    {
        var windows = Native.List();
        var query = new TextBox { ToolTip = "Filter by window or program" };
        var rows = V();
        var preview = Box(T("Preview unavailable", 13, "muted"), "bg", 14);
        preview.Width = 284;
        preview.Height = 188;
        preview.VerticalAlignment = VerticalAlignment.Top;
        var detail = T("", 14, "muted");
        detail.MaxWidth = 276;
        detail.MaxHeight = 84;
        var side = V(preview, detail);
        var scroll = new ScrollViewer { Content = rows, Height = 324, Width = 338, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var content = V(T("Window switcher", 22, "ink", true), T("Type to filter    /    ↑ ↓ to browse    /    Enter to focus", 13, "muted"), query, H(scroll, side));
        content.Margin = new(18);
        var screen = F.Screen.FromPoint(F.Cursor.Position);
        if (screen.WorkingArea.Width / Native.Scale(screen) < 690)
            side.Visibility = Visibility.Collapsed;
        popup?.Close();
        var win = new Window
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Topmost = true,
            ShowInTaskbar = false,
            Background = B("card"),
            SizeToContent = SizeToContent.WidthAndHeight,
            Content = content,
            Left = -20000,
            Top = -20000,
            Title = "Lunos windows"
        };
        popup = win;
        nint thumb = 0;
        int index = 0;
        var choices = new List<Win>();
        var buttons = new List<Button>();
        void Release()
        {
            if (thumb != 0)
                DwmUnregisterThumbnail(thumb);
            thumb = 0;
        }
        void Select(int i)
        {
            Release();
            if (choices.Count == 0)
            {
                detail.Text = "";
                return;
            }
            index = (i + choices.Count) % choices.Count;
            for (int j = 0; j < buttons.Count; j++)
                buttons[j].Background = j == index ? B("tint") : Brushes.Transparent;
            buttons[index].BringIntoView();
            var item = choices[index];
            detail.Text = item.Title;
            if (!win.IsVisible || side.Visibility != Visibility.Visible || !Native.Same(item))
                return;
            win.UpdateLayout();
            var hwnd = new WindowInteropHelper(win).Handle;
            if (DwmRegisterThumbnail(hwnd, item.Id, out thumb) != 0)
            {
                thumb = 0;
                return;
            }
            var offset = preview.TranslatePoint(new Point(0, 0), win);
            var scale = VisualTreeHelper.GetDpi(win).DpiScaleX;
            var r = Native.Bounds(item.Id);
            double f = Math.Min(268d / Math.Max(1, r.Width), 172d / Math.Max(1, r.Height));
            double x = offset.X + (284 - r.Width * f) / 2, y = offset.Y + (188 - r.Height * f) / 2;
            var properties = new Thumbnail { Flags = 13, Visible = 1, Opacity = 255, Left = (int)(scale * x), Top = (int)(scale * y), Right = (int)(scale * (x + r.Width * f)), Bottom = (int)(scale * (y + r.Height * f)) };
            if (DwmUpdateThumbnailProperties(thumb, ref properties) != 0)
                Release();
        }
        void Focus(Win item)
        {
            win.Close();
            Native.Focus(item);
        }
        void Refresh()
        {
            choices = FilterWindows(windows, query.Text);
            buttons.Clear();
            rows.Children.Clear();
            foreach (var item in choices)
            {
                var label = T("   " + item.Title, 14);
                label.Width = 236;
                label.TextWrapping = TextWrapping.NoWrap;
                label.TextTrimming = TextTrimming.CharacterEllipsis;
                var b = Btn(H(IconFor(item.Exe, 24), label), () => Focus(item), false, item.Title);
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                buttons.Add(b);
                rows.Children.Add(b);
            }
            if (choices.Count == 0)
                rows.Children.Add(T("No matching windows", 14, "muted"));
            Select(0);
        }
        win.Closed += (_, _) => { Release(); if (popup == win) popup = null; };
        win.Deactivated += (_, _) => win.Dispatcher.InvokeAsync(() => { if (win.IsVisible && !win.IsActive) win.Close(); });
        win.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                win.Close();
            else if (e.Key == Key.Enter && choices.Count > 0)
                Focus(choices[index]);
            else if (e.Key is Key.Up or Key.Down or Key.Tab)
                Select(index + (e.Key == Key.Up || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1));
            else
                return;
            e.Handled = true;
        };
        query.TextChanged += (_, _) => Refresh();
        win.Show();
        win.UpdateLayout();
        Place(win, screen, (x, y) => ((screen.WorkingArea.Width - x) / 2, (screen.WorkingArea.Height - y) / 2));
        win.Activate();
        query.Focus();
        Refresh();
    }
}
