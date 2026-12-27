global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Diagnostics;
global using System.Windows;
global using System.Windows.Media;
global using System.Windows.Media.Imaging;
global using System.Windows.Controls;
global using System.Windows.Input;
global using System.Windows.Interop;
global using System.Windows.Threading;
global using System.Text.Json;
global using System.Threading.Tasks;
global using F = System.Windows.Forms;
global using static Lunos.Ui;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Data.Sqlite;
namespace Lunos;

record Palette(string Name, string Back, string Surface, string Text, string Accent);
class Config
{
    public int Theme = 0, Size = 48, Gap = 8, Margin = 12, Opacity = 95, Refresh = 2, Height = 40, Minutes = 25, WidgetSize = 100, Speed = 100;
    public bool Bar = true, Dock = true, Running = true, Stats = true, Title = true, Power = true, Clock = false, Monitor = false, Note = false, Timer = false, Music = false, Wave = false, Hide = false, Auto = false, Startup = false, All = false, Motion = true, Seconds = false, Workspaces = true, ChangeWall = false, Economy = false, Network = true;
    public bool Analog, SpeedMeter, Battery, Todo, Locked, Rotate;
    public int Period = 30;
    public string Tasks = "";
    public List<string> Playlist = new();
    public string Layout = "Master", Edge = "Bottom", Wallpaper = "Lunar ridge", Key = "Space", EscapeKey = "F12", Memo = "", Exclude = "", Modules = "Workspaces,Title,Clock,Stats,Network,Audio,Power", Screen = "";
    public string[] Names = ["Home", "Development", "Browser", "Media", "Gaming"];
    public Dictionary<string, double[]> Points = new();
    public List<string> Pins = new();
    public List<Palette> Themes = [
    new("Lunos Midnight","#0B0D14","#141722","#CDD6F4","#B4A1FF"),
 new("Catppuccin Mocha","#1E1E2E","#313244","#CDD6F4","#F5C2E7"),
 new("Catppuccin Latte","#EFF1F5","#E6E9EF","#4C4F69","#8839EF"),
 new("Tokyo Night","#1A1B26","#24283B","#C0CAF5","#7AA2F7"),
 new("Nord","#2E3440","#3B4252","#ECEFF4","#88C0D0"),
 new("Dracula","#282A36","#44475A","#F8F8F2","#FF79C6"),
 new("Rose Pine","#191724","#26233A","#E0DEF4","#EBBCBA"),
 new("Gruvbox","#282828","#3C3836","#EBDBB2","#FABD2F"),
 new("AMOLED Black","#000000","#121212","#FAFAFA","#67E8F9"),
 new("Arctic White","#F5F8FF","#E6EDFA","#213453","#245ACC"),
 new("Sakura","#281825","#42283B","#FFEFF5","#FFA8C4"),
 new("Forest","#0B1C19","#142F28","#E2F6EC","#85DCAB")];
    public Palette Current => Themes[Theme];
    public Config Copy() => Store.Decode(Store.Encode(this));
}
class Store : ObservableObject
{
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lunos");
    static JsonSerializerOptions opt = new() { IncludeFields = true, WriteIndented = true, IgnoreReadOnlyProperties = true };
    public static string Encode(Config c) => JsonSerializer.Serialize(c, opt);
    public static Config Decode(string data)
    {
        var c = JsonSerializer.Deserialize<Config>(data, opt);
        if (c.Period is < 1 or > 1440 || c.Playlist.Count > 100 || c.Names.Length != 5 || c.Themes.Count > 100 || c.Theme < 0 || c.Theme >= c.Themes.Count || c.Size is < 24 or > 80 || c.Height is < 32 or > 64 || c.Refresh is < 1 or > 30 || c.WidgetSize is < 60 or > 180 || c.Opacity is < 40 or > 100 || c.Gap is < 0 or > 40 || c.Margin is < 0 or > 60 || c.Minutes is < 1 or > 180 || c.Speed is < 25 or > 200 || c.Pins.Any(p => !Valid(p)) || c.Names.Any(string.IsNullOrWhiteSpace) || c.Points.Values.Any(p => p.Length != 2) || !new[] { "Space", "Oem3", "L", "F2", "F3" }.Contains(c.Key) || !new[] { "F10", "F11", "F12" }.Contains(c.EscapeKey))
            throw new InvalidDataException("Invalid configuration");
        if (c.Names.Any(x => x.Length > 80) || c.Tasks == null || c.Memo == null || c.Exclude == null || c.Modules == null || c.Pins.Count > 80 || c.Playlist.Append(c.Wallpaper).Any(x => !Art.Names.Contains(x) && (!Path.IsPathFullyQualified(x) || x.StartsWith(@"\\") || !new[] { ".png", ".jpg", ".jpeg", ".bmp" }.Contains(Path.GetExtension(x).ToLowerInvariant()))))
            throw new InvalidDataException("Invalid image or desktop profile");
        foreach (var t in c.Themes)
            Check(t);
        return c;
    }
    public static bool Valid(string p) => Path.IsPathFullyQualified(p) && !p.StartsWith(@"\\") && new[] { ".exe", ".lnk" }.Contains(Path.GetExtension(p).ToLowerInvariant());
    public static void Check(Palette t)
    {
        if (string.IsNullOrWhiteSpace(t.Name) || t.Name.Length > 40 || new[] { t.Back, t.Surface, t.Text, t.Accent }.Any(s => !System.Text.RegularExpressions.Regex.IsMatch(s, "^#[0-9a-fA-F]{6}$")))
            throw new InvalidDataException("Use a name and six-digit hex colors.");
    }
    string status = "Preview mode   /   Your desktop is unchanged";
    public string Status
    {
        get => status; set => SetProperty(ref status, value);
    }
    public Config Saved = new(), Edit;
    public string PathDb;
    public Store(string folder)
    {
        Directory.CreateDirectory(folder);
        PathDb = Path.Combine(folder, "state.db");
        using var q = Query("CREATE TABLE IF NOT EXISTS settings(id TEXT PRIMARY KEY,data TEXT)");
        q.ExecuteNonQuery();
        try
        {
            if (Read("main") is string s)
                Saved = Decode(s);
        }
        catch { Status = "Could not load profile. Using defaults."; }
        Edit = Saved.Copy();
    }
    SqliteConnection db;
    SqliteCommand Query(string sql)
    {
        if (db == null)
        {
            db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = PathDb }.ToString());
            db.Open();
        }
        var q = db.CreateCommand();
        q.CommandText = sql;
        return q;
    }
    public string Read(string key)
    {
        using var q = Query("SELECT data FROM settings WHERE id=$id");
        q.Parameters.AddWithValue("$id", key);
        return q.ExecuteScalar() as string;
    }
    public void Write(string key, string data)
    {
        using var q = Query("INSERT OR REPLACE INTO settings VALUES ($id,$value)");
        q.Parameters.AddWithValue("$id", key);
        q.Parameters.AddWithValue("$value", data);
        q.ExecuteNonQuery();
    }
    public void Commit()
    {
        var next = Edit.Copy();
        Write("undo", Encode(Saved));
        Saved = next;
        Save();
    }
    public void Save() => Write("main", Encode(Saved));
}
