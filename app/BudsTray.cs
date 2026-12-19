// BudsTray: the icon next to the clock. The logo, with the emptier earbud's battery as a bar
// (red at 20% or less, grey while disconnected). Redrawn only when something changes.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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

    public void Update(BudsInfo b, bool isConnected)
    {
        connected = isConnected;
        int? level = !connected ? null : b.Left == null ? b.Right : b.Right == null ? b.Left : Math.Min(b.Left.Value, b.Right.Value);
        string text = connected ? Part("L", b.Left) + Part("R", b.Right) + Part("Case", b.Case) : "Disconnected";
        string state = text + level;
        if (state == drawn) return;
        drawn = state;

        text = (name.Length > 30 ? name.Substring(0, 30) : name) + "\n" + (text == "" ? "Connected" : text.Trim());
        icon.Text = text;   // Windows allows 63 characters
        var old = icon.Icon;
        icon.Icon = Draw(level, connected);
        if (old != null) { DestroyIcon(old.Handle); old.Dispose(); }
    }

    static string Part(string label, int? level) { return level == null ? "" : label + " " + level + "%  "; }

    // The logo is a picture inside the program (see the build line); only the live part is drawn on top.
    static Bitmap Logo(string name, int size, bool faded)
    {
        var bitmap = new Bitmap(size, size);
        using (var stream = typeof(BudsTray).Assembly.GetManifestResourceStream(name))
        using (var logo = new Bitmap(stream))
        using (var g = Graphics.FromImage(bitmap))
        using (var look = new ImageAttributes())
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            look.SetWrapMode(WrapMode.TileFlipXY);   // no pale edge from the scaling
            if (faded) look.SetColorMatrix(new ColorMatrix(new[] {   // grey and half see-through
                new[] { 0.3f, 0.3f, 0.3f, 0, 0 }, new[] { 0.59f, 0.59f, 0.59f, 0, 0 }, new[] { 0.11f, 0.11f, 0.11f, 0, 0 },
                new[] { 0, 0, 0, 0.7f, 0 }, new[] { 0.22f, 0.22f, 0.22f, 0, 1f } }));
            g.DrawImage(logo, new Rectangle(0, 0, size, size), 0, 0, logo.Width, logo.Height, GraphicsUnit.Pixel, look);
        }
        return bitmap;
    }

    // Battery level as a bar, snapped to whole pixels so it stays sharp at 16 to 32 pixels
    static void Bar(Graphics g, int size, double left, double top, double right, double percent)
    {
        int x = (int)Math.Round(size * left), y = (int)Math.Round(size * top), w = (int)Math.Round(size * right) - x, h = Math.Max(2, (int)Math.Round(size * 0.1));
        using (var track = new SolidBrush(Color.FromArgb(95, Color.White))) g.FillRectangle(track, x, y, w, h);
        int full = percent <= 0 ? 0 : Math.Max(1, (int)Math.Round(w * Math.Min(100, percent) / 100));
        g.FillRectangle(Brushes.White, x, y, full, h);
    }

    static Icon Draw(int? level, bool connected)
    {
        int size = SystemInformation.SmallIconSize.Width;
        using (var bitmap = Logo(connected && level <= 20 ? "tray-low.png" : "tray.png", size, !connected))
        using (var g = Graphics.FromImage(bitmap))
        {
            Bar(g, size, 0.2, 0.8, 0.8, connected ? level ?? 100 : 0);
            return Icon.FromHandle(bitmap.GetHicon());
        }
    }

    public void Dispose() { icon.Visible = false; icon.Dispose(); }
}
