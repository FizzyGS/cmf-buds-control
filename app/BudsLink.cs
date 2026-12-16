// BudsLink: talks to CMF / Nothing earbuds over their own Bluetooth control channel
// (the one the Nothing X phone app uses). No pairing changes, no drivers, no internet.
//
// Frame: 55 60 01 | command (2, low byte first) | length (2) | id (1) | payload | CRC16 (2)
// The buds answer command 0xC0xx with 0x40xx, and push changes as 0xE0xx.
// Protocol reference: github.com/radiance-project/ear-web

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

class BudsEndPoint : EndPoint
{
    readonly ulong address; readonly Guid service;
    public BudsEndPoint(ulong address, Guid service) { this.address = address; this.service = service; }
    public override AddressFamily AddressFamily { get { return (AddressFamily)32; } }   // AF_BTH
    public override SocketAddress Serialize()
    {
        var sa = new SocketAddress((AddressFamily)32, 30);
        byte[] a = BitConverter.GetBytes(address), g = service.ToByteArray();
        for (int i = 0; i < 8; i++) sa[2 + i] = a[i];
        for (int i = 0; i < 16; i++) sa[10 + i] = g[i];
        return sa;
    }
    public override EndPoint Create(SocketAddress s) { return this; }
}

class BudsLink : IDisposable
{
    static readonly Guid Service = new Guid("aeac4a03-dff5-498f-843a-34487cf133eb");
    readonly Socket socket;
    readonly List<byte> buffer = new List<byte>();
    readonly byte[] chunk = new byte[1024];
    readonly object sendLock = new object();
    byte nextId;

    public BudsLink(string address)
    {
        socket = new Socket((AddressFamily)32, SocketType.Stream, (ProtocolType)3);   // RFCOMM
        try { socket.Connect(new BudsEndPoint(Convert.ToUInt64(address, 16), Service)); }
        catch { socket.Close(); throw; }
    }

    static ushort Crc(IList<byte> data, int count)
    {
        ushort crc = 0xFFFF;
        for (int i = 0; i < count; i++)
        {
            crc ^= data[i];
            for (int b = 0; b < 8; b++) crc = (ushort)((crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1);
        }
        return crc;
    }

    public void Send(int command, params byte[] payload)
    {
        lock (sendLock)
        {
            var f = new List<byte> { 0x55, 0x60, 0x01, (byte)command, (byte)(command >> 8), (byte)payload.Length, (byte)(payload.Length >> 8), ++nextId };
            f.AddRange(payload);
            ushort crc = Crc(f, f.Count);
            f.Add((byte)crc); f.Add((byte)(crc >> 8));
            socket.Send(f.ToArray());
        }
    }

    // Waits up to timeoutMs for one message. False = nothing arrived. Throws when the link drops.
    public bool Receive(int timeoutMs, out int command, out byte[] payload)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            if (TakeFrame(out command, out payload)) return true;
            int left = timeoutMs - (int)clock.ElapsedMilliseconds;
            if (left <= 0 || !socket.Poll(left * 1000, SelectMode.SelectRead)) return false;
            int n = socket.Receive(chunk);
            if (n == 0) throw new SocketException(10054);
            for (int i = 0; i < n; i++) buffer.Add(chunk[i]);
        }
    }

    bool TakeFrame(out int command, out byte[] payload)
    {
        command = 0; payload = null;
        while (true)
        {
            int start = buffer.IndexOf(0x55);
            if (start < 0) { buffer.Clear(); return false; }
            buffer.RemoveRange(0, start);
            if (buffer.Count < 8) return false;
            int length = buffer[5] | buffer[6] << 8;
            if (length > 2048) { buffer.RemoveAt(0); continue; }
            bool hasCrc = (buffer[1] & 0x20) != 0;
            int total = 8 + length + (hasCrc ? 2 : 0);
            if (buffer.Count < total) return false;
            if (hasCrc && Crc(buffer, 8 + length) != (buffer[8 + length] | buffer[9 + length] << 8)) { buffer.RemoveAt(0); continue; }
            command = buffer[3] | buffer[4] << 8;
            payload = buffer.GetRange(8, length).ToArray();
            buffer.RemoveRange(0, total);
            return true;
        }
    }

    public void Dispose() { socket.Close(); }
}
