// BudsTray: the icon next to the clock. The ring shows the emptier earbud's battery
// (orange at 20% or less, faint while disconnected). Redrawn only when something changes.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

class BudsTray : IDisposable
{
    public event Action Clicked, ConnectClicked, DisconnectClicked, QuitClicked;

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly NotifyIcon icon = new NotifyIcon();
    readonly string name, startName, startCommand;
    bool connected; string drawn;

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);

    public BudsTray(string address, string name)
    {
        this.name = name;
        startName = "CmfBuds-" + address;
        startCommand = "\"" + Application.ExecutablePath + "\" " + address + " \"" + name + "\" /tray";

        var show = new MenuItem("Show", (s, e) => Raise(Clicked)) { DefaultItem = true };
        var link = new MenuItem("Connect", (s, e) => Raise(connected ? DisconnectClicked : ConnectClicked));
        var start = new MenuItem("Start with Windows", (s, e) => ToggleStart());
        var quit = new MenuItem("Quit", (s, e) => Raise(QuitClicked));
        var menu = new ContextMenu(new[] { show, link, start, new MenuItem("-"), quit });
        menu.Popup += (s, e) => { link.Text = connected ? "Disconnect" : "Connect"; start.Checked = StartsWithWindows(); };
        icon.ContextMenu = menu;
        icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Raise(Clicked); };
        Update(new BudsInfo(), false);
        icon.Visible = true;
    }

    static void Raise(Action a) { if (a != null) a(); }

    bool StartsWithWindows()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey)) return key != null && (key.GetValue(startName) as string) == startCommand;
    }

    void ToggleStart()
    {
        bool on = StartsWithWindows();
        using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            if (on) key.DeleteValue(startName, false); else key.SetValue(startName, startCommand);
    }

    static bool LightTaskbar()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            return key != null && (key.GetValue("SystemUsesLightTheme") as int?) == 1;
    }

    public void Update(BudsInfo b, bool isConnected)
    {
        connected = isConnected;
        int? level = !connected ? null : b.Left == null ? b.Right : b.Right == null ? b.Left : Math.Min(b.Left.Value, b.Right.Value);
        string text = connected ? Part("L", b.Left) + Part("R", b.Right) + Part("Case", b.Case) : "Disconnected";
        bool light = LightTaskbar();
        string state = text + level + light;
        if (state == drawn) return;
        drawn = state;

        text = (name.Length > 30 ? name.Substring(0, 30) : name) + "\n" + (text == "" ? "Connected" : text.Trim());
        icon.Text = text;   // Windows allows 63 characters
        var old = icon.Icon;
        icon.Icon = Draw(level, light);
        if (old != null) { DestroyIcon(old.Handle); old.Dispose(); }
    }

    static string Part(string label, int? level) { return level == null ? "" : label + " " + level + "%  "; }

    Icon Draw(int? level, bool light)
    {
        int size = SystemInformation.SmallIconSize.Width;
        Color ink = light ? Color.FromArgb(0x1F, 0x1E, 0x1C) : Color.FromArgb(0xF3, 0xF1, 0xEC);
        if (level <= 20) ink = light ? Color.FromArgb(0xC8, 0x47, 0x0E) : Color.FromArgb(0xFF, 0x7A, 0x3D);
        using (var bitmap = new Bitmap(size, size))
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float stroke = size / 7f, dot = size * 0.36f;
            var ring = new RectangleF(stroke / 2, stroke / 2, size - stroke - 0.5f, size - stroke - 0.5f);
            using (var faint = new Pen(Color.FromArgb(light ? 90 : 150, ink), stroke)) g.DrawEllipse(faint, ring);
            if (connected) using (var full = new Pen(ink, stroke)) g.DrawArc(full, ring, -90, 3.6f * (level ?? 100));
            using (var fill = new SolidBrush(connected ? ink : Color.FromArgb(light ? 90 : 150, ink))) g.FillEllipse(fill, (size - dot) / 2, (size - dot) / 2, dot, dot);
            return Icon.FromHandle(bitmap.GetHicon());
        }
    }

    public void Dispose() { icon.Visible = false; icon.Dispose(); }
}
