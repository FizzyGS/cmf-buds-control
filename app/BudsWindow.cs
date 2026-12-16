// BudsWindow: the small card in the bottom right corner. It only draws and passes
// on clicks; CmfBuds.cs decides what happens and BudsInfo holds what the earbuds reported.
// WinForms on purpose: it opens in about 1 second here, WPF needed 3 to 4.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// What the earbuds told us so far. Null = not reported.
class BudsInfo
{
    public int? Left, Right, Case;
    public bool LeftCharging, RightCharging, CaseCharging, HasBattery;
    public string Noise, Sound, Bass, Spatial, LowLag, InEar, Dual, Firmware;
    public byte BassLevel = 2;          // as the earbuds count it: twice the level shown
    public byte[] CustomSound, Touch;   // kept as received

    public static readonly string[] SoundNames = { "Dirac Opteo", "Rock", "Electronic", "Pop", "Enhance vocals", "Classical", "Custom" };
    static readonly string[] NoiseNames = { null, "Cancelling, high", "Cancelling, mid", "Cancelling, low", "Cancelling, adaptive" };

    public static readonly int[] Questions = { 0xC007, 0xC01E, 0xC050, 0xC04E, 0xC04F, 0xC041, 0xC00E, 0xC027, 0xC028, 0xC042, 0xC044, 0xC018 };

    static string OnOff(bool on) { return on ? "On" : "Off"; }

    // Takes one message from the buds. Answers are 0x40xx, changes they announce are 0xE0xx.
    public void Read(int command, byte[] p)
    {
        if (p.Length == 0) return;
        switch (command | 0x8000)
        {
            case 0xC007: case 0xE001: ReadBattery(p); break;
            case 0xC01E: case 0xE003: ReadNoise(p); break;
            case 0xC050: Sound = p[0] < SoundNames.Length ? SoundNames[p[0]] : "Preset " + p[0]; break;
            case 0xC04E: if (p.Length > 1) { Bass = p[0] == 1 ? "Level " + p[1] / 2 : "Off"; BassLevel = p[1]; } break;
            case 0xC04F: Spatial = OnOff(p[0] != 0); break;
            case 0xC044: if (p.Length >= 44 && p[0] == 3) CustomSound = p; break;
            case 0xC018: if (p.Length >= 1 + 4 * p[0]) Touch = p; break;
            case 0xC041: LowLag = OnOff(p[0] == 1); break;
            case 0xC00E: if (p.Length > 2) InEar = OnOff(p[2] == 1); break;
            case 0xC027: if (p[0] != 1) Dual = "Off"; else if (Dual == null || Dual == "Off") Dual = "On"; break;
            case 0xC028: ReadDevices(p); break;
            case 0xC042: Firmware = Encoding.ASCII.GetString(p).Trim('\0', ' '); break;
        }
    }

    // Custom sound: count, total gain, then 3 bands of (filter, gain, frequency, width).
    // The earbuds want the total gain to cancel out the loudest band.
    public float CustomGain(int band) { return BitConverter.ToSingle(CustomSound, 6 + band * 13); }

    public byte[] WithCustomGain(int band, float gain)
    {
        var p = (byte[])CustomSound.Clone();
        BitConverter.GetBytes(gain).CopyTo(p, 6 + band * 13);
        float highest = 0;
        for (int i = 0; i < 3; i++) highest = Math.Max(highest, BitConverter.ToSingle(p, 6 + i * 13));
        BitConverter.GetBytes(0 - highest).CopyTo(p, 1);
        return p;
    }

    // Touch controls: count, then (device, button, gesture, action) records. Null = not reported.
    public byte? TouchAction(int device, int button, int gesture)
    {
        for (int i = 0; Touch != null && i < Touch[0]; i++)
            if (Touch[1 + i * 4] == device && Touch[2 + i * 4] == button && Touch[3 + i * 4] == gesture) return Touch[4 + i * 4];
        return null;
    }

    void ReadBattery(byte[] p)   // count, then (which, level + charging bit) pairs
    {
        int? left = null, right = null, box = null;
        for (int i = 0; i < p[0] && 2 + i * 2 < p.Length; i++)
        {
            int level = Math.Min(100, p[2 + i * 2] & 127); bool charging = (p[2 + i * 2] & 128) != 0;
            switch (p[1 + i * 2])
            {
                case 2: left = level; LeftCharging = charging; break;
                case 3: right = level; RightCharging = charging; break;
                case 4: box = level; CaseCharging = charging; break;
            }
        }
        Left = left; Right = right; Case = box; HasBattery = true;
    }

    void ReadNoise(byte[] p)   // (type, value, unused) triples; type 1 is the current mode
    {
        for (int i = 0; i + 1 < p.Length; i += 3)
        {
            if (p[i] != 1) continue;
            int v = p[i + 1];
            if (v >= 1 && v <= 4) Noise = NoiseNames[v];
            else if (v == 0 || v == 5) Noise = "Off";
            else if (v == 7 || v == 0xFE) Noise = "Transparency";
        }
    }

    void ReadDevices(byte[] p)   // devices the buds are connected to right now
    {
        if (p.Length < 3 || Dual == "Off") return;
        var names = new List<string>();
        int at = 3;
        for (int i = 0; i < p[2] && at + 8 <= p.Length; i++)
        {
            int length = Math.Min(p[at + 7] & 127, p.Length - at - 8);
            if ((p[at] & 0x0F) != 0) names.Add(Encoding.UTF8.GetString(p, at + 8, length).Trim('\0', ' '));
            at += 8 + length;
        }
        if (names.Count > 0) Dual = string.Join(" + ", names.ToArray());
    }
}

class BudsWindow : Form
{
    public event Action ConnectClicked;
    public event BudsSettings.Sender Changed;   // a setting to send to the earbuds
    public bool Quitting;   // otherwise closing only hides the card; the tray icon stays

    static readonly Color Card = Color.FromArgb(0x1F, 0x1E, 0x1C), Ink = Color.FromArgb(0xF3, 0xF1, 0xEC), Quiet = Color.FromArgb(0xA9, 0xA6, 0x9F),
        Faint = Color.FromArgb(0x6E, 0x6B, 0x66), Track = Color.FromArgb(0x3A, 0x38, 0x35), Hover = Color.FromArgb(0x4A, 0x48, 0x44), Low = Color.FromArgb(0xFF, 0x7A, 0x3D);

    readonly float scale;
    readonly Label title, status;
    readonly Button close, connect;
    readonly Gauge[] gauges = { new Gauge("Left", false), new Gauge("Right", false), new Gauge("Case", true) };
    readonly List<Row> rows = new List<Row>();
    BudsInfo shown = new BudsInfo();
    ContextMenu openMenu;
    bool showInfo, wantConnect, placed;
    Point grab;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x88; return p; } }   // topmost, not in the taskbar

    public BudsWindow(string name)
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false;
        BackColor = Card; ForeColor = Ink; Text = name; KeyPreview = true; DoubleBuffered = true;
        Font = new Font("Segoe UI", 13 * scale, GraphicsUnit.Pixel);

        title = NewLabel(name, Ink); title.Font = new Font("Segoe UI Semibold", 16 * scale, GraphicsUnit.Pixel); title.AutoEllipsis = true;
        status = NewLabel("", Quiet);
        connect = NewButton("Connect", Track);
        connect.Click += (s, e) => { if (ConnectClicked != null) ConnectClicked(); };
        close = NewButton("", Card); close.AccessibleName = "Close";
        close.Click += (s, e) => Close();
        close.Paint += (s, e) =>
        {
            float a = 4.5f * scale, x = close.Width / 2f, y = close.Height / 2f;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Quiet, 1.4f * scale)) { e.Graphics.DrawLine(pen, x - a, y - a, x + a, y + a); e.Graphics.DrawLine(pen, x + a, y - a, x - a, y + a); }
        };
        foreach (var gauge in gauges) { gauge.Scaling = scale; gauge.Font = Font; Drag(gauge); Controls.Add(gauge); }
        AddMenu("Noise control", b => b.Noise, () => BudsSettings.Noise(shown, Send));
        AddMenu("Sound", b => b.Sound, () => BudsSettings.Sound(shown, Send));
        AddMenu("Ultra Bass", b => b.Bass, () => BudsSettings.Bass(shown, Send));
        AddSwitch("Spatial audio", b => b.Spatial, on => Send(BudsSettings.SetSpatial, on, 0));
        AddSwitch("Low lag mode", b => b.LowLag, on => Send(BudsSettings.SetLowLag, on == 1 ? (byte)1 : (byte)2, 0));
        AddSwitch("In-ear detection", b => b.InEar, on => Send(BudsSettings.SetInEar, 1, 1, on));
        AddSwitch("Dual connection", b => b.Dual, on =>
        {
            if (BudsSettings.Confirm("The earbuds restart to turn this " + (on == 1 ? "on" : "off") + ". Sound stops for a few seconds.", "Dual connection")) Send(BudsSettings.SetDual, on);
        });
        AddMenu("Touch controls", b => b.Touch == null ? null : "Change", () => BudsSettings.Touch(shown, Send));
        AddMenu("Find earbuds", b => b.HasBattery ? "Ring" : null, () => BudsSettings.Find(Send));
        AddRow("Firmware", b => b.Firmware);
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Drag(this);
        Arrange();
    }

    void Send(int command, params byte[] payload) { if (Changed != null) Changed(command, payload); }

    Row AddRow(string name, Func<BudsInfo, string> read)
    {
        var row = new Row(name, read) { Scaling = scale, Font = Font };
        rows.Add(row); Controls.Add(row);
        return row;
    }

    void AddMenu(string name, Func<BudsInfo, string> read, Func<ContextMenu> menu)
    {
        var row = AddRow(name, read);
        row.Kind = RowKind.Menu;
        // Windows delivers the choice after Show returns, so a menu is only thrown away when the next one opens
        row.Click += (s, e) =>
        {
            if (openMenu != null) openMenu.Dispose();
            openMenu = menu();
            openMenu.Show(row, new Point(row.Width, row.Height), LeftRightAlignment.Left);
        };
    }

    void AddSwitch(string name, Func<BudsInfo, string> read, Action<byte> set)
    {
        var row = AddRow(name, read);
        row.Kind = RowKind.Switch;
        row.Click += (s, e) => set(row.Value == "Off" ? (byte)1 : (byte)0);
    }

    int S(double v) { return (int)Math.Round(v * scale); }

    Label NewLabel(string text, Color color)
    {
        var l = new Label { Text = text, ForeColor = color, UseMnemonic = false };
        Drag(l); Controls.Add(l);
        return l;
    }

    Button NewButton(string text, Color back)
    {
        var b = new Button { Text = text, BackColor = back, ForeColor = Ink, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0; b.FlatAppearance.MouseOverBackColor = Hover; b.FlatAppearance.MouseDownBackColor = Track;
        Controls.Add(b);
        return b;
    }

    void Drag(Control c)
    {
        c.MouseDown += (s, e) => grab = e.Location;
        c.MouseMove += (s, e) => { if (e.Button == MouseButtons.Left) Location = new Point(Left + e.X - grab.X, Top + e.Y - grab.Y); };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2;   // Windows 11 rounded corners; older Windows ignores this
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (Quitting || e.CloseReason == CloseReason.WindowsShutDown) return;
        e.Cancel = true;
        Hide();
    }

    void Arrange()
    {
        SuspendLayout();
        int pad = S(20), width = S(368), inner = width - 2 * pad, y = S(14);
        close.SetBounds(width - pad - S(24), S(12), S(32), S(32));
        title.SetBounds(pad - S(3), y, inner - S(36), S(24)); y += S(25);
        int statusHeight = TextRenderer.MeasureText(status.Text + " ", Font, new Size(inner - S(36), 0), TextFormatFlags.WordBreak).Height;
        status.SetBounds(pad - S(3), y, inner - S(30), statusHeight + S(2)); y += statusHeight;
        if (wantConnect) { y += S(14); connect.SetBounds(pad, y, inner, S(36)); y += S(36); }
        connect.Visible = wantConnect;
        if (showInfo)
        {
            y += S(18);
            for (int i = 0; i < 3; i++) gauges[i].SetBounds(pad + i * (inner - S(96)) / 2, y, S(96), S(130));
            y += S(138);
            foreach (var row in rows) { row.SetBounds(pad - S(8), y, inner + S(16), S(28)); y += S(28); }
        }
        foreach (Control c in gauges) c.Visible = showInfo;
        foreach (Control c in rows) c.Visible = showInfo;
        int height = y + S(16);
        if (placed) SetBounds(Left, Bottom - height, width, height);   // grow upwards, also after being dragged
        else
        {
            var area = Screen.PrimaryScreen.WorkingArea;
            SetBounds(area.Right - width - S(20), area.Bottom - height - S(20), width, height);
            placed = true;
        }
        ResumeLayout();
    }

    public void SetStatus(string text, bool canConnect)
    {
        if (status.Text == text && wantConnect == canConnect) return;
        status.Text = text;
        wantConnect = canConnect;
        Arrange();
    }

    public void ShowInfo(bool show)
    {
        if (showInfo == show) return;
        showInfo = show;
        Arrange();
    }

    // Old readings stay visible but faded while the earbuds are not connected.
    public void SetLive(bool live)
    {
        foreach (var g in gauges) { g.Live = live; g.Invalidate(); }
        foreach (var r in rows) r.SetLive(live);
    }

    public void Apply(BudsInfo b)
    {
        if (b.HasBattery)
        {
            gauges[0].Set(b.Left, b.LeftCharging); gauges[1].Set(b.Right, b.RightCharging); gauges[2].Set(b.Case, b.CaseCharging);
        }
        shown = b;
        foreach (var r in rows) r.Set(r.Read(b));
    }

    enum RowKind { Text, Menu, Switch }

    // One setting: its name, and a value, a value with a menu, or an on/off switch.
    class Row : Control
    {
        public float Scaling = 1; public RowKind Kind; public string Value;
        public readonly Func<BudsInfo, string> Read;
        readonly string name; bool live, over;

        public Row(string name, Func<BudsInfo, string> read)
        {
            this.name = name; Read = read;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);   // two quick clicks are two clicks
            TabStop = false; AccessibleName = name;
        }

        bool Usable { get { return live && Value != null && Kind != RowKind.Text; } }

        public void Set(string value) { if (value != Value) { Value = value; Refreshed(); } }
        public void SetLive(bool on) { if (on != live) { live = on; Refreshed(); } }

        void Refreshed()
        {
            TabStop = Usable; Cursor = Usable ? Cursors.Hand : Cursors.Default;
            AccessibleName = name + " " + Value;
            AccessibleRole = Kind == RowKind.Switch ? AccessibleRole.CheckButton : Kind == RowKind.Menu ? AccessibleRole.ButtonMenu : AccessibleRole.StaticText;
            Invalidate();
        }

        protected override void OnClick(EventArgs e) { if (Usable) base.OnClick(e); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (Usable) Focus(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            bool marked = Usable && (over || (Focused && ShowFocusCues));
            g.Clear(marked ? Track : Card);
            int pad = (int)(8 * Scaling), right = Width - pad;
            Color ink = live ? Ink : Faint;
            const TextFormatFlags Line = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, name, Font, new Rectangle(pad, 0, (int)(140 * Scaling), Height), live ? Quiet : Faint, Line);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            string text = Value ?? "–";
            if (Kind == RowKind.Switch && Value != null)
            {
                bool on = Value != "Off";
                float w = 30 * Scaling, h = 16 * Scaling, x = right - w, y = (Height - h) / 2, dot = 10 * Scaling, gap = (h - dot) / 2;
                using (var path = new GraphicsPath())
                {
                    path.AddArc(x, y, h, h, 90, 180); path.AddArc(x + w - h, y, h, h, 270, 180); path.CloseFigure();
                    if (on) using (var fill = new SolidBrush(ink)) g.FillPath(fill, path);
                    else using (var line = new Pen(live ? Quiet : Faint, 1.4f * Scaling)) g.DrawPath(line, path);
                }
                using (var fill = new SolidBrush(on ? Card : live ? Quiet : Faint)) g.FillEllipse(fill, on ? x + w - gap - dot : x + gap, y + gap, dot, dot);
                right -= (int)(38 * Scaling);
                if (text == "On" || text == "Off") return;   // the switch says it; device names still show
            }
            else if (Kind == RowKind.Menu && Value != null)
            {
                float a = 3.5f * Scaling, x = right - a, y = Height / 2f;
                using (var pen = new Pen(live ? Quiet : Faint, 1.4f * Scaling)) g.DrawLines(pen, new[] { new PointF(x - a, y - a / 2), new PointF(x, y + a / 2), new PointF(x + a, y - a / 2) });
                right -= (int)(14 * Scaling);
            }
            int left = pad + (int)(142 * Scaling);
            TextRenderer.DrawText(g, text, Font, new Rectangle(left, 0, right - left, Height), ink, Line | TextFormatFlags.Right);
        }
    }

    // Battery outline: round for an earbud, a rounded square for the case. Orange means 20% or less.
    class Gauge : Control
    {
        public float Scaling = 1; public bool Live = true;
        readonly string name; readonly bool square;
        int? level; string note = "";

        public Gauge(string name, bool square)
        {
            this.name = name; this.square = square;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            AccessibleName = name;
        }

        public void Set(int? newLevel, bool charging)
        {
            level = newLevel;
            note = level == null ? "No reading" : charging ? "Charging" : level <= 20 ? "Low" : "";
            AccessibleName = (name + " " + (level == null ? "" : level + "% ") + note).Trim();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            float stroke = 5 * Scaling, size = 84 * Scaling, side = size - stroke, x = (Width - side) / 2, y = stroke / 2, r = square ? 22 * Scaling : side / 2;
            Color main = !Live ? Faint : note == "Low" ? Low : Ink;
            using (var path = new GraphicsPath())
            {
                float d = 2 * r, middle = x + side / 2;   // clockwise from the top middle
                path.AddLine(middle, y, x + side - r, y);
                path.AddArc(x + side - d, y, d, d, 270, 90); path.AddArc(x + side - d, y + side - d, d, d, 0, 90);
                path.AddArc(x, y + side - d, d, d, 90, 90); path.AddArc(x, y, d, d, 180, 90);
                path.AddLine(x + r, y, middle, y);
                using (var pen = new Pen(Track, stroke) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
                if (level > 0) using (var pen = new Pen(main, stroke) { LineJoin = LineJoin.Round })
                {
                    double length = 4 * (side - d) + 2 * Math.PI * r;
                    if (level < 100) pen.DashPattern = new[] { (float)(length / stroke * level.Value / 100), 1000f };
                    g.DrawPath(pen, path);
                }
            }
            const TextFormatFlags Center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            using (var big = new Font("Segoe UI Semibold", 21 * Scaling, GraphicsUnit.Pixel))
                TextRenderer.DrawText(g, level == null ? "–" : level + "%", big, new Rectangle(0, 0, Width, (int)size), Live ? Ink : Faint, Center);
            int line = (int)(18 * Scaling), below = (int)(size + 7 * Scaling);
            TextRenderer.DrawText(g, name, Font, new Rectangle(0, below, Width, line), Live ? Ink : Faint, Center);
            TextRenderer.DrawText(g, note, Font, new Rectangle(0, below + line, Width, line), note == "Low" && Live ? Low : Live ? Quiet : Faint, Center);
        }
    }
}
