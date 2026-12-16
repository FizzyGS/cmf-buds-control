// BudsSettings: the menus that change settings on the earbuds. Each choice is one message
// (command + payload). The card then shows what the earbuds report back, not what was clicked.

using System;
using System.Collections.Generic;
using System.Windows.Forms;

static class BudsSettings
{
    public const int SetNoise = 0xF00F, SetSound = 0xF01D, SetCustomSound = 0xF041, SetBass = 0xF051, SetSpatial = 0xF052,
        SetLowLag = 0xF040, SetInEar = 0xF004, SetDual = 0xF01A, SetTouch = 0xF003, Ring = 0xF002;

    public delegate void Sender(int command, params byte[] payload);

    static readonly string[] NoiseNames = { "Off", "Transparency", "Cancelling, adaptive", "Cancelling, high", "Cancelling, mid", "Cancelling, low" };
    static readonly byte[] NoiseValues = { 5, 7, 4, 1, 2, 3 };

    static MenuItem Choice(string text, bool current, Action pick)
    {
        return new MenuItem(text, (s, e) => pick()) { Checked = current, RadioCheck = true };
    }

    public static ContextMenu Noise(BudsInfo b, Sender send)
    {
        var menu = new ContextMenu();
        for (int i = 0; i < NoiseNames.Length; i++)
        {
            byte value = NoiseValues[i];
            menu.MenuItems.Add(Choice(NoiseNames[i], b.Noise == NoiseNames[i], () => send(SetNoise, 1, value, 0)));
        }
        return menu;
    }

    public static ContextMenu Sound(BudsInfo b, Sender send)
    {
        var menu = new ContextMenu();
        for (int i = 0; i < BudsInfo.SoundNames.Length; i++)
        {
            byte value = (byte)i;
            menu.MenuItems.Add(Choice(BudsInfo.SoundNames[i], b.Sound == BudsInfo.SoundNames[i], () => send(SetSound, value, 0)));
        }
        if (b.CustomSound == null) return menu;
        menu.MenuItems.Add("-");
        // The earbuds keep the bands in the order mid, treble, bass
        menu.MenuItems.Add(Band("Custom bass", b, 2, send));
        menu.MenuItems.Add(Band("Custom mid", b, 0, send));
        menu.MenuItems.Add(Band("Custom treble", b, 1, send));
        return menu;
    }

    static MenuItem Band(string name, BudsInfo b, int band, Sender send)
    {
        int now = (int)Math.Round(b.CustomGain(band));
        var item = new MenuItem(name + "\t" + Signed(now));
        for (int gain = 6; gain >= -6; gain--)
        {
            int value = gain;
            item.MenuItems.Add(Choice(Signed(gain), gain == now, () => { send(SetCustomSound, b.WithCustomGain(band, value)); send(SetSound, 6, 0); }));
        }
        return item;
    }

    static string Signed(int v) { return v > 0 ? "+" + v : v.ToString(); }

    public static ContextMenu Bass(BudsInfo b, Sender send)
    {
        var menu = new ContextMenu();
        menu.MenuItems.Add(Choice("Off", b.Bass == "Off", () => send(SetBass, 0, b.BassLevel)));
        for (int i = 1; i <= 5; i++)
        {
            byte wire = (byte)(i * 2);
            menu.MenuItems.Add(Choice("Level " + i, b.Bass != "Off" && b.BassLevel == wire, () => send(SetBass, 1, wire)));
        }
        return menu;
    }

    public static ContextMenu Find(Sender send)
    {
        var menu = new ContextMenu();
        menu.MenuItems.Add(new MenuItem("Ring left earbud", (s, e) => StartRing(2, "left", send)));
        menu.MenuItems.Add(new MenuItem("Ring right earbud", (s, e) => StartRing(3, "right", send)));
        menu.MenuItems.Add("-");
        menu.MenuItems.Add(new MenuItem("Stop ringing", (s, e) => { send(Ring, 2, 0); send(Ring, 3, 0); }));
        return menu;
    }

    static void StartRing(byte side, string name, Sender send)
    {
        if (Confirm("The " + name + " earbud will ring loudly until you choose Stop ringing. Make sure it is not in your ear.", "Find earbuds")) send(Ring, side, 1);
    }

    public static bool Confirm(string text, string title)
    {
        return MessageBox.Show(text, title, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2, MessageBoxOptions.DefaultDesktopOnly) == DialogResult.OK;
    }

    // ---- touch controls and the case dial ----

    class Gesture
    {
        public readonly int Button, Type; public readonly string Name; public readonly byte[] Actions;
        public Gesture(int button, int type, string name, params byte[] actions) { Button = button; Type = type; Name = name; Actions = actions; }
    }

    static readonly Gesture[] EarGestures =
    {
        new Gesture(1, 2, "Double tap", 2, 9, 8, 11, 1),
        new Gesture(1, 3, "Triple tap", 9, 8, 11, 1),
        new Gesture(1, 7, "Tap and hold", 10, 22, 20, 21, 11, 1),
        new Gesture(1, 9, "Double tap and hold", 18, 19, 11, 1),
    };
    static readonly Gesture[] DialGestures =
    {
        new Gesture(1, 10, "Turn", 23, 1),
        new Gesture(1, 1, "Press", 2, 9, 8, 11, 17, 1),
        new Gesture(1, 2, "Double press", 2, 9, 8, 11, 17, 1),
        new Gesture(1, 3, "Triple press", 2, 9, 8, 11, 17, 1),
        new Gesture(1, 7, "Press and hold", 10, 11, 17, 1),
        new Gesture(9, 2, "Double press, calls", 3, 25, 1),
        new Gesture(9, 3, "Triple press, calls", 26, 1),
    };

    static string ActionName(byte action)
    {
        switch (action)
        {
            case 1: return "Nothing";
            case 2: return "Play or pause";
            case 3: return "Answer call";
            case 8: return "Previous track";
            case 9: return "Next track";
            case 10: return "Noise control: all modes";
            case 11: return "Voice assistant";
            case 17: return "Low lag mode on or off";
            case 18: return "Volume up";
            case 19: return "Volume down";
            case 20: return "Noise control: cancelling and off";
            case 21: return "Noise control: transparency and off";
            case 22: return "Noise control: transparency and cancelling";
            case 23: return "Volume";
            case 25: return "Answer call, then mute or unmute";
            case 26: return "Hang up or decline";
            default: return "Action " + action;
        }
    }

    // Only lists gestures the earbuds reported themselves.
    public static ContextMenu Touch(BudsInfo b, Sender send)
    {
        var menu = new ContextMenu();
        AddSide(menu, "Left earbud", 2, EarGestures, b, send);
        AddSide(menu, "Right earbud", 3, EarGestures, b, send);
        AddSide(menu, "Case dial", 4, DialGestures, b, send);
        return menu;
    }

    static void AddSide(ContextMenu menu, string name, byte device, Gesture[] gestures, BudsInfo b, Sender send)
    {
        var side = new MenuItem(name);
        foreach (var each in gestures)
        {
            var gesture = each;
            byte? now = b.TouchAction(device, gesture.Button, gesture.Type);
            if (now == null) continue;
            var item = new MenuItem(gesture.Name);
            foreach (byte option in gesture.Actions)
            {
                byte action = option;
                item.MenuItems.Add(Choice(ActionName(action), now == action, () => send(SetTouch, 1, device, (byte)gesture.Button, (byte)gesture.Type, action)));
            }
            side.MenuItems.Add(item);
        }
        if (side.MenuItems.Count > 0) menu.MenuItems.Add(side);
    }
}
