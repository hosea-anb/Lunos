using System.Runtime.InteropServices;
using System.Text;
using R = System.Drawing.Rectangle;
namespace Lunos;

record Win(nint Id, string Title, string Exe, int Pid);
static class Native
{
    const string U = "user32.dll";
    public delegate bool Visit(nint w, nint l);
    [DllImport(U)] static extern bool EnumWindows(Visit visit, nint l);
    [DllImport(U)] static extern bool IsWindowVisible(nint w);
    [DllImport(U)] public static extern bool IsIconic(nint w);
    [DllImport(U)] public static extern bool IsZoomed(nint w);
    [DllImport(U)] public static extern nint GetForegroundWindow();
    [DllImport(U)] static extern nint GetWindow(nint w, int cmd);
    [DllImport(U)] static extern int GetWindowLongW(nint w, int index);
    [DllImport(U)] static extern int GetWindowThreadProcessId(nint w, out int pid);
    [DllImport(U, CharSet = CharSet.Unicode)] static extern int GetWindowText(nint w, StringBuilder s, int len);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint w, int key, out int val, int len);
    [DllImport(U)] static extern bool SetForegroundWindow(nint w);
    [DllImport(U)] public static extern bool ShowWindowAsync(nint w, int cmd);
    [DllImport(U)] public static extern bool PostMessageW(nint w, int msg, nint a, nint b);
    [DllImport(U)] public static extern bool SetWindowPos(nint w, nint after, int x, int y, int width, int height, int flags);
    [DllImport(U)] public static extern bool RegisterHotKey(nint w, int id, uint mod, uint key);
    [DllImport(U)] public static extern bool UnregisterHotKey(nint w, int id);
    [DllImport(U)] public static extern bool LockWorkStation();
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(int action, int len, StringBuilder data, int mode);
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx([In, Out] ulong[] data);
    [DllImport(U)] static extern bool GetWindowRect(nint w, out RectI rect);
    [DllImport(U)] public static extern uint GetDpiForWindow(nint w);
    [DllImport("shcore")] static extern int GetDpiForMonitor(nint m, int type, out uint x, out uint y);
    [DllImport(U)] static extern nint MonitorFromPoint(System.Drawing.Point p, int flags);
    public static double Scale(F.Screen s) => GetDpiForMonitor(MonitorFromPoint(s.Bounds.Location, 2), 0, out uint x, out _) == 0 ? x / 96d : 1;
    struct RectI
    {
        public int l, t, r, b;
    }
    public static R Bounds(nint w)
    {
        GetWindowRect(w, out var r);
        return R.FromLTRB(r.l, r.t, r.r, r.b);
    }
    public static bool Full(nint w)
    {
        if (w == 0 || IsZoomed(w) || IsIconic(w))
            return false;
        var b = F.Screen.FromHandle(w).Bounds;
        return Bounds(w).Contains(b) && GetWindow(w, 4) == 0 && Caption(w) != "Program Manager";
    }
    public static string Caption(nint w)
    {
        var buf = new StringBuilder(512);
        GetWindowText(w, buf, 512);
        return buf.ToString();
    }
    public static bool CanTile(Win w) => !IsZoomed(w.Id) && !IsIconic(w.Id) && !Full(w.Id) && (GetWindowLongW(w.Id, -16) & 0x40000) != 0 && w.Exe != "";
    public static bool Same(Win w)
    {
        GetWindowThreadProcessId(w.Id, out var pid);
        return pid == w.Pid;
    }
    public static List<Win> List()
    {
        var list = new List<Win>();
        EnumWindows((w, _) =>
        {
            if (!IsWindowVisible(w) || GetWindow(w, 4) != 0 || (GetWindowLongW(w, -20) & 0x80) != 0)
                return true;
            GetWindowThreadProcessId(w, out var id);
            if (id == Environment.ProcessId || id == 0)
                return true;
            var title = Caption(w);
            if (title == "" || title == "Program Manager" || DwmGetWindowAttribute(w, 14, out var cloaked, 4) == 0 && cloaked != 0)
                return true;
            string path = "";
            try
            {
                using var p = Process.GetProcessById(id);
                path = p.MainModule?.FileName ?? "";
            }
            catch { }
            list.Add(new(w, title, path, id));
            return true;
        }, 0);
        return list;
    }
    public static void Focus(Win w)
    {
        if (!Same(w))
            return;
        if (IsIconic(w.Id))
            ShowWindowAsync(w.Id, 9);
        SetForegroundWindow(w.Id);
    }
    static long lastIdle, lastTotal;
    public static double Cpu;
    public static int Ram;
    public static void Measure()
    {
        if (GetSystemTimes(out var idle, out var k, out var u) && k + u > lastTotal)
        {
            Cpu = 100d * (1 - (idle - lastIdle) / (double)(k + u - lastTotal));
            lastTotal = k + u;
            lastIdle = idle;
        }
        ulong[] data = new ulong[8];
        data[0] = 64;
        if (GlobalMemoryStatusEx(data))
            Ram = (int)(data[0] >> 32);
    }
    public static string Stats => $"CPU {Cpu:0}%    RAM {Ram}%";
    public static string Battery()
    {
        var p = F.SystemInformation.PowerStatus;
        return p.BatteryChargeStatus.HasFlag(F.BatteryChargeStatus.NoSystemBattery) || p.BatteryLifePercent > 1 ? "" : $"   {p.BatteryLifePercent:P0}";
    }
    public static string Wall()
    {
        var b = new StringBuilder(1024);
        if (!SystemParametersInfo(115, 1024, b, 0))
            throw new IOException("Could not read the wallpaper.");
        return b.ToString();
    }
    public static void SetWall(string path)
    {
        if (!SystemParametersInfo(20, 0, new StringBuilder(path), 3))
            throw new IOException("Windows could not set this wallpaper.");
    }
}
class Manager
{
    public Dictionary<nint, (Win w, R rect)> original = new();
    public Dictionary<nint, (Win w, int space)> groups = new();
    public HashSet<nint> minimized = new(), floating = new();
    public int Space = 0;
    public Win Last;
    public List<Win> Windows = new();
    string stamp = "";
    public void Poll(Config c)
    {
        Windows = Native.List();
        var fg = Windows.FirstOrDefault(w => w.Id == Native.GetForegroundWindow());
        if (fg != null)
            Last = fg;
        foreach (var pair in groups.ToArray())
            if (!Native.Same(pair.Value.w))
            {
                groups.Remove(pair.Key);
                minimized.Remove(pair.Key);
            }
        var next = string.Join(",", Windows.Where(Native.CanTile).Select(w => w.Id).Order());
        if (c.Auto && next != stamp)
            Tile(c);
        stamp = next;
    }
    public void Switch(int n)
    {
        Space = n;
        foreach (var (id, g) in groups)
        {
            if (!Native.Same(g.w) || Native.Full(id))
                continue;
            if (g.space != n && !Native.IsIconic(id))
            {
                Native.ShowWindowAsync(id, 6);
                minimized.Add(id);
            }
            else if (g.space == n && minimized.Remove(id))
                Native.ShowWindowAsync(id, 9);
        }
        var first = groups.Values.FirstOrDefault(x => x.space == n);
        if (first.w != null)
            Native.Focus(first.w);
    }
    public void Assign(Win w, int n)
    {
        if (w == null)
            return;
        groups[w.Id] = (w, n);
        Switch(Space);
    }
    public static R[] Arrange(R r, int count, string layout, int gap)
    {
        if (count == 0)
            return [];
        R Cell(int i, int cols, int rows)
        {
            int x = i % cols, y = i / cols;
            var w = (r.Width + gap) / cols;
            var h = (r.Height + gap) / rows;
            return new(r.X + w * x, r.Y + h * y, w - gap, h - gap);
        }
        if (layout == "Master" && count > 1)
        {
            int a = (int)(r.Width * .57);
            return new[] { new R(r.X, r.Y, a - gap, r.Height) }.Concat(Arrange(new(r.X + a, r.Y, r.Width - a, r.Height), count - 1, "Stack", gap)).ToArray();
        }
        int cols = layout == "Columns" ? count : layout == "Grid" ? (int)Math.Ceiling(Math.Sqrt(count)) : 1;
        return Enumerable.Range(0, count).Select(i => layout == "Monocle" ? r : Cell(i, cols, (count + cols - 1) / cols)).ToArray();
    }
    public void Tile(Config c)
    {
        foreach (var screen in F.Screen.AllScreens)
        {
            var list = Windows.Where(w => Native.Same(w) && Native.CanTile(w) && !floating.Contains(w.Id) && F.Screen.FromHandle(w.Id).DeviceName == screen.DeviceName && !c.Exclude.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains(Path.GetFileNameWithoutExtension(w.Exe), StringComparer.OrdinalIgnoreCase)).OrderBy(w => w.Id).ToArray();
            var area = screen.WorkingArea;
            double scale = Native.Scale(screen);
            int Px(int x) => (int)(x * scale);
            area.Inflate(-Px(c.Margin), -Px(c.Margin));
            if (c.Bar)
            {
                area.Y += Px(c.Height + 18);
                area.Height -= Px(c.Height + 18);
            }
            if (c.Dock && !c.Hide)
            {
                int d = Px(c.Size + 40);
                if (c.Edge == "Bottom")
                    area.Height -= d;
                else
                {
                    area.Width -= d;
                    if (c.Edge == "Left")
                        area.X += d;
                }
            }
            var rects = Arrange(area, list.Length, c.Layout, Px(c.Gap));
            if (rects.Any(r => r.Width < Px(270) || r.Height < Px(150)))
                continue;
            for (int i = 0; i < list.Length; i++)
            {
                var w = list[i];
                var r = rects[i];
                original.TryAdd(w.Id, (w, Native.Bounds(w.Id)));
                Move(w, r);
            }
        }
    }
    static void Move(Win w, R r)
    {
        if (Native.Same(w) && !Native.Full(w.Id))
            Native.SetWindowPos(w.Id, 0, r.X, r.Y, r.Width, r.Height, 0x4014);
    }
    public void Resize(int dx, int dy)
    {
        var w = Last;
        if (w == null || !Native.Same(w) || !Native.CanTile(w))
            return;
        var area = F.Screen.FromHandle(w.Id).WorkingArea;
        var r = Native.Bounds(w.Id);
        original.TryAdd(w.Id, (w, r));
        r.Width = Math.Clamp(r.Width + dx * 32, 280, Math.Max(280, area.Right - r.Left));
        r.Height = Math.Clamp(r.Height + dy * 32, 180, Math.Max(180, area.Bottom - r.Top));
        Move(w, r);
    }
    public void Direction(int dx, int dy, bool swap)
    {
        var w = Last;
        if (w == null || !Native.Same(w))
            return;
        var a = Native.Bounds(w.Id);
        var other = Windows.Where(v => v.Id != w.Id && Native.CanTile(v)).Select(v => (v, b: Native.Bounds(v.Id))).Where(t => (t.b.X - a.X) * dx + (t.b.Y - a.Y) * dy > 0).OrderBy(t => Math.Abs(t.b.X - a.X) + Math.Abs(t.b.Y - a.Y)).FirstOrDefault();
        if (other.v == null)
            return;
        if (swap && Native.CanTile(w))
        {
            original.TryAdd(w.Id, (w, a));
            original.TryAdd(other.v.Id, other);
            Move(w, other.b);
            Move(other.v, a);
        }
        else
            Native.Focus(other.v);
    }
    public void Restore()
    {
        foreach (var id in minimized)
            if (groups.TryGetValue(id, out var g) && Native.Same(g.w))
                Native.ShowWindowAsync(id, 9);
        foreach (var p in original.Values)
            if (!Native.IsZoomed(p.w.Id))
                Move(p.w, p.rect);
        original.Clear();
        minimized.Clear();
        groups.Clear();
        floating.Clear();
        stamp = "";
        Space = 0;
    }
}
