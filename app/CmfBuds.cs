// CmfBuds: connects paired Bluetooth headphones or speakers with one click.
// Uses the Bluetooth audio driver's own "one-shot reconnect" request (the same
// thing Windows Settings > Connect does), so no drivers get reloaded.
//
// Windows answers that request at once, but the sound can take 10 to 15 seconds to
// come up when the headphones were fully disconnected. So this shows a small card
// while it connects (the link usually takes 1 to 5 seconds, the sound up to 35).
// The card then shows live info from the earbuds: battery, noise control, sound and
// more (BudsLink.cs reads it, BudsWindow.cs draws it), and changes their settings
// (BudsSettings.cs). Closing it
// leaves a tray icon (BudsTray.cs). Clicking the shortcut again brings the card back,
// and reconnects if the earbuds dropped.
// After the speaker comes up, it taps volume up + down so sound starts.
//
// Usage: CmfBuds.exe ADDRESS NAME               connect
//        CmfBuds.exe ADDRESS NAME /disconnect   disconnect
//        CmfBuds.exe ADDRESS NAME /tray         only the tray icon, connect nothing

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class CmfBuds
{

    // ---- Core Audio COM interfaces ----
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorCo { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        [PreserveSig] int OpenPropertyStore(int access, out IntPtr store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceTopology
    {
        [PreserveSig] int GetConnectorCount(out uint count);
        [PreserveSig] int GetConnector(uint index, out IConnector connector);
    }

    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IConnector
    {
        [PreserveSig] int GetConnectorType(out int type);
        [PreserveSig] int GetDataFlow(out int flow);
        [PreserveSig] int ConnectTo(IntPtr other);
        [PreserveSig] int Disconnect();
        [PreserveSig] int IsConnected(out bool connected);
        [PreserveSig] int GetConnectedTo(out IntPtr other);
        [PreserveSig] int GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct KSPROPERTY { public Guid Set; public int Id; public int Flags; }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IKsControl
    {
        [PreserveSig] int KsProperty(ref KSPROPERTY prop, int propLen, IntPtr data, int dataLen, out int returned);
    }

    static readonly Guid KSPROPSETID_BtAudio = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");
    const int KSPROPERTY_ONESHOT_RECONNECT = 0;
    const int KSPROPERTY_ONESHOT_DISCONNECT = 1;
    const int KSPROPERTY_TYPE_GET = 1;
    const int CLSCTX_ALL = 23;
    const int DEVICE_STATE_ACTIVE = 1;
    const int DEVICE_STATEMASK_ALL = 0xF;
    const int eAll = 2;

    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, int flags, IntPtr extra);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBoxW(IntPtr h, string text, string caption, int type);

    // Is the radio link up? (It comes up several seconds before the sound does.)
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct BLUETOOTH_DEVICE_INFO
    {
        public int dwSize; public ulong Address; public uint ClassOfDevice;
        public int fConnected, fRemembered, fAuthenticated;
        public long LastSeen1, LastSeen2, LastUsed1, LastUsed2;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string szName;
    }
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);
    [DllImport("uxtheme.dll", EntryPoint = "#135")] static extern int SetPreferredAppMode(int mode);

    // Menus that match the dark card. Windows 10 version 1903 or newer; older ones keep light menus.
    static void DarkMenus()
    {
        int build;
        var value = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "") as string;
        if (!int.TryParse(value, out build) || build < 18362) return;
        try { SetPreferredAppMode(2); } catch (EntryPointNotFoundException) { }
    }

    [DllImport("bthprops.cpl")] static extern int BluetoothGetDeviceInfo(IntPtr radio, ref BLUETOOTH_DEVICE_INFO info);

    static bool LinkUp(string address)
    {
        var info = new BLUETOOTH_DEVICE_INFO { dwSize = Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO)), Address = Convert.ToUInt64(address, 16) };
        return BluetoothGetDeviceInfo(IntPtr.Zero, ref info) == 0 && info.fConnected != 0;
    }

    const int WaitSeconds = 35;
    const int AskAgainSeconds = 12;   // only while the link is still down; asking more often gets in the way

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length < 2 || args[0].Length != 12)
        {
            MessageBoxW(IntPtr.Zero, "Usage: CmfBuds.exe ADDRESS NAME [/disconnect | /tray]", "Connect Bluetooth audio", 0x30);
            return 2;
        }
        string address = args[0].ToUpperInvariant(), name = args[1];
        if (args.Length > 2 && args[2].ToLowerInvariant() == "/disconnect")
        {
            string error = Run(address, name, true, null);
            if (error == null) return 0;
            MessageBoxW(IntPtr.Zero, error, "Connect Bluetooth audio", 0x30);
            return 1;
        }

        bool first;
        using (new Mutex(true, "CmfBuds-" + address, out first))
        using (var clickedAgain = new EventWaitHandle(false, EventResetMode.AutoReset, "CmfBuds-Show-" + address))
        {
            if (!first) { clickedAgain.Set(); return 0; }   // the open card comes forward and reconnects if needed
            new Card(address, name, clickedAgain, args.Length > 2 && args[2].ToLowerInvariant() == "/tray").Run();
            return 0;
        }
    }

    // Runs the card and the tray icon. With the card open the info is live. With it hidden the
    // program is nearly asleep: a quick "still connected?" every 5 seconds, and a battery
    // reading every 5 minutes, with the channel to the earbuds closed in between.
    class Card
    {
        const int HiddenCheckMs = 5000, HiddenBatteryMinutes = 5;

        readonly string address, name;
        readonly bool startHidden;
        readonly EventWaitHandle clickedAgain;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly object gate = new object();
        BudsInfo info = new BudsInfo();
        BudsWindow view;
        BudsTray tray;
        Thread connecting;
        volatile bool ready, closed, visible, busy, hadSound, askAgain;
        volatile BudsLink open;   // the channel to the earbuds while the card is showing
        volatile string status = "Disconnected"; volatile bool canConnect = true;

        public Card(string address, string name, EventWaitHandle clickedAgain, bool startHidden)
        {
            this.address = address; this.name = name; this.clickedAgain = clickedAgain; this.startHidden = startHidden;
        }

        void Ui(Action a)
        {
            if (!ready || closed) return;
            try { view.BeginInvoke(a); } catch (InvalidOperationException) { }   // closed at this very moment
        }

        void Say(string text, bool offerConnect)
        {
            status = text; canConnect = offerConnect;
            Ui(() => view.SetStatus(status, canConnect));
        }

        public void Run()
        {
            if (!startHidden) Connect();   // before the window is even built, so no time is lost
            SetProcessDPIAware();
            DarkMenus();
            Application.EnableVisualStyles();
            view = new BudsWindow(name);
            view.SetLive(false);
            view.ConnectClicked += Connect;
            view.Changed += Change;
            view.VisibleChanged += (s, e) => { visible = view.Visible; wake.Set(); if (!visible) Trim(); };
            var handle = view.Handle;   // lets the other threads reach the window while it is hidden

            tray = new BudsTray(address, name);
            tray.Clicked += () => { if (view.Visible) view.Hide(); else { view.Show(); view.Activate(); } };
            tray.ConnectClicked += () => { view.Show(); Connect(); };
            tray.DisconnectClicked += () => Start(() => { CmfBuds.Run(address, name, true, null); wake.Set(); });
            tray.QuitClicked += () => { view.Quitting = true; view.Close(); Application.ExitThread(); };

            ready = true;
            view.SetStatus(status, canConnect);
            if (startHidden) Trim(); else view.Show();
            Start(WatchInfo); Start(WatchClicks);
            Application.Run();
            closed = true;
            tray.Dispose();
            if (connecting != null) connecting.Join();   // the sound may still be coming up
        }

        static Thread Start(ThreadStart work)
        {
            var t = new Thread(work, 256 * 1024) { IsBackground = true };
            t.Start();
            return t;
        }

        // Hands memory that was only needed to draw the card back to Windows.
        static void Trim()
        {
            GC.Collect();
            SetProcessWorkingSetSize(new IntPtr(-1), new IntPtr(-1), new IntPtr(-1));
        }

        void Connect()
        {
            lock (gate) { if (busy) return; busy = true; }
            hadSound = false;
            Say("Connecting...", false);
            connecting = Start(() =>
            {
                string error = CmfBuds.Run(address, name, false, () => { Say("Connected, starting sound...", false); wake.Set(); });
                Say(error ?? "Connected", error != null);
                busy = false;
                wake.Set();
            });
        }

        void WatchClicks()
        {
            while (true)
            {
                clickedAgain.WaitOne();
                Ui(() => { view.Show(); view.Activate(); });
                if (!SoundUp(address)) Connect();
            }
        }

        // The info channel itself keeps the radio link alive, so after connecting the sound
        // decides whether the earbuds still count as connected, not the link.
        bool InUse()
        {
            bool sound = SoundUp(address);
            if (sound && !hadSound)
            {
                hadSound = true;
                if (!busy) Say("Connected", false);   // connected by itself or from Windows
            }
            else if (!sound && hadSound && !busy) { hadSound = false; Say("Disconnected", true); }
            return sound || (busy && LinkUp(address));
        }

        // Only talks to the buds while they are in use, so it never wakes them up.
        void WatchInfo()
        {
            int failures = 0;
            bool wasInUse = false, haveBattery = false;
            var lastBattery = System.Diagnostics.Stopwatch.StartNew();
            while (!closed)
            {
                bool inUse = InUse();
                if (!inUse && wasInUse) Ui(() => { view.SetLive(false); tray.Update(info, false); });
                if (inUse && !wasInUse) { info = new BudsInfo(); Ui(() => tray.Update(info, true)); }
                if (!inUse) haveBattery = false;
                bool due = !haveBattery || lastBattery.Elapsed.TotalMinutes >= HiddenBatteryMinutes;
                wasInUse = inUse;
                int pause = visible ? 1000 : HiddenCheckMs;
                if (inUse && (visible || due))
                {
                    try
                    {
                        using (var link = new BudsLink(address))
                        {
                            failures = 0;
                            if (visible) { open = link; try { ReadInfo(link); } finally { open = null; } pause = 0; }
                            else { Ask(link, 0xC007); Show(); }
                        }
                        haveBattery = true; lastBattery.Restart();
                    }
                    catch (System.Net.Sockets.SocketException)
                    {
                        // Other brands have no such channel: after a few tries, show just the connection.
                        if (++failures == 4) Ui(() => view.ShowInfo(false));
                        if (failures >= 4) { haveBattery = true; lastBattery.Restart(); pause = HiddenCheckMs; }
                        else pause = 2000;
                    }
                }
                if (pause > 0) wake.WaitOne(pause);
            }
        }

        void Ask(BudsLink link, int question)
        {
            int command; byte[] payload;
            if (question == 0xC028) link.Send(question, 0); else link.Send(question);
            if (link.Receive(400, out command, out payload)) info.Read(command, payload);
        }

        // Sends one setting. The earbuds confirm it, which wakes ReadInfo to read everything again.
        void Change(int command, byte[] payload)
        {
            var link = open;
            if (link == null) return;
            try { link.Send(command, payload); askAgain = true; }
            catch (System.Net.Sockets.SocketException) { }   // the link just dropped; WatchInfo notices
            catch (ObjectDisposedException) { }
        }

        void ReadInfo(BudsLink link)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double nextAsk = 0;
            while (!closed && visible && InUse())
            {
                int command; byte[] payload;
                if (askAgain || clock.Elapsed.TotalSeconds >= nextAsk)
                {
                    askAgain = false;
                    foreach (int question in BudsInfo.Questions) Ask(link, question);
                    Show();
                    nextAsk = clock.Elapsed.TotalSeconds + 15;
                }
                // Sleeps until the buds announce a change, at most a second.
                if (link.Receive(1000, out command, out payload)) { info.Read(command, payload); Show(); }
            }
        }

        void Show() { Ui(() => { view.Apply(info); view.SetLive(true); view.ShowInfo(true); tray.Update(info, true); }); }
    }

    // Finding the speakers means scanning every audio device, so the result is kept and only
    // refreshed now and then (pairing again can change it). Checking a known speaker is cheap.
    static readonly List<string> knownSpeakers = new List<string>();
    static int checksLeft;

    static bool SoundUp(string address)
    {
        lock (knownSpeakers)
        {
            try
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCo();
                if (checksLeft-- <= 0 || knownSpeakers.Count == 0)
                {
                    knownSpeakers.Clear();
                    FindAudio(enumerator, address, knownSpeakers, new List<string>());
                    checksLeft = 60;
                }
                return AnyActive(enumerator, knownSpeakers);
            }
            catch (Exception) { return false; }   // Windows audio is restarting
        }
    }

    // Returns null when it worked, otherwise the message to show.
    // Calls onLinked once, as soon as the headphones are linked.
    static string Run(string address, string name, bool disconnect, Action onLinked)
    {
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCo();
            var speakers = new List<string>();
            var filters = new List<string>();
            FindAudio(enumerator, address, speakers, filters);
            if (filters.Count == 0) return "Couldn't find " + name + ". Is it still paired with this PC?";
            if (disconnect) { Ask(enumerator, filters, KSPROPERTY_ONESHOT_DISCONNECT); return null; }
            if (AnyActive(enumerator, speakers)) { onLinked(); return null; }   // already connected

            var clock = System.Diagnostics.Stopwatch.StartNew();
            Ask(enumerator, filters, KSPROPERTY_ONESHOT_RECONNECT);
            double lastAsk = 0;
            bool linked = false;
            while (clock.Elapsed.TotalSeconds < WaitSeconds)
            {
                bool active = AnyActive(enumerator, speakers);
                if (!linked && (active || LinkUp(address))) { linked = true; onLinked(); }
                if (active)
                {
                    Thread.Sleep(300); // let Windows switch the default output
                    TapKey(0xAF);      // VK_VOLUME_UP
                    TapKey(0xAE);      // VK_VOLUME_DOWN
                    return null;
                }
                double now = clock.Elapsed.TotalSeconds;
                if (now - lastAsk >= AskAgainSeconds && !LinkUp(address))
                {
                    Ask(enumerator, filters, KSPROPERTY_ONESHOT_RECONNECT);
                    lastAsk = now;
                }
                Thread.Sleep(100);
            }
            return "Couldn't connect to " + name + ". Check it is switched on (or out of its case) and not busy with your phone.";
        }
        catch (Exception ex) { return ex.Message; }
    }

    // Collects the speakers that belong to this Bluetooth address and the driver objects that control them
    static void FindAudio(IMMDeviceEnumerator enumerator, string address, List<string> speakers, List<string> filters)
    {
        IMMDeviceCollection all;
        Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(eAll, DEVICE_STATEMASK_ALL, out all));
        uint count; all.GetCount(out count);
        Guid iidTopology = typeof(IDeviceTopology).GUID;
        for (uint i = 0; i < count; i++)
        {
            try
            {
                IMMDevice ep; if (all.Item(i, out ep) != 0) continue;
                object o; if (ep.Activate(ref iidTopology, CLSCTX_ALL, IntPtr.Zero, out o) != 0) continue;
                IConnector conn; if (((IDeviceTopology)o).GetConnector(0, out conn) != 0) continue;
                string filterId; if (conn.GetDeviceIdConnectedTo(out filterId) != 0 || filterId == null) continue;
                if (filterId.ToUpperInvariant().IndexOf(address) < 0) continue;
                string id; ep.GetId(out id);
                if (id != null && id.StartsWith("{0.0.0.")) speakers.Add(id); // {0.0.0.*} = render endpoints
                if (!filters.Contains(filterId)) filters.Add(filterId);
            }
            catch { }
        }
    }

    static void Ask(IMMDeviceEnumerator enumerator, List<string> filters, int request)
    {
        Guid iidKs = typeof(IKsControl).GUID;
        foreach (var id in filters)
        {
            try
            {
                IMMDevice filter; if (enumerator.GetDevice(id, out filter) != 0) continue;
                object ks; if (filter.Activate(ref iidKs, CLSCTX_ALL, IntPtr.Zero, out ks) != 0) continue;
                var prop = new KSPROPERTY { Set = KSPROPSETID_BtAudio, Id = request, Flags = KSPROPERTY_TYPE_GET };
                int returned;
                ((IKsControl)ks).KsProperty(ref prop, Marshal.SizeOf(typeof(KSPROPERTY)), IntPtr.Zero, 0, out returned);
            }
            catch { }
        }
    }

    static bool AnyActive(IMMDeviceEnumerator enumerator, List<string> speakers)
    {
        foreach (var id in speakers)
        {
            IMMDevice d; int state;
            if (enumerator.GetDevice(id, out d) == 0 && d.GetState(out state) == 0 && state == DEVICE_STATE_ACTIVE) return true;
        }
        return false;
    }

    static void TapKey(byte vk)
    {
        keybd_event(vk, 0, 0, IntPtr.Zero);
        keybd_event(vk, 0, 2, IntPtr.Zero); // KEYEVENTF_KEYUP
    }
}
