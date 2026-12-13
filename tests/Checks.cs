using System;
using System.IO.MemoryMappedFiles;
using System.Drawing;
using System.Net;
using System.Net.Sockets;

class Checks
{
    [STAThread]
    static int Main()
    {
        try
        {
            TrackerForm.CheckAll();
            Console.WriteLine("Passed frame selection, virtual video and UDP checks.");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}

partial class TrackerForm
{
    static void Require(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException(message);
    }

    internal static void CheckAll()
    {
        using (var form = new TrackerForm("--preview"))
        {
            form.CheckSelection();
            form.CheckVideo();
            form.CheckUdp();
        }
    }

    void CheckSelection()
    {
        byte[] bright = { 200 }, dark = { 10 };
        Require(!SelectFrame(ref bright, 200, -1), "Auto must wait for a pair");
        Require(SelectFrame(ref dark, 10, -1) && dark[0] == 10, "Auto fallback");
        Require(!SelectFrame(ref bright, 200, 1), "Wait for both tags");
        Require(SelectFrame(ref dark, 10, 0), "Dark frame missing");
        Require(!SelectFrame(ref bright, 200, 1), "Illuminated frame leaked");
        mode.SelectedIndex = 4;
        Require(!SelectFrame(ref bright, 200, 1) && SelectFrame(ref dark, 10, 0) && dark[0] == 200,
                "Brighter pair");
    }

    void CheckVideo()
    {
        string key = "BrioTest-" + Guid.NewGuid();
        byte[] pixels = new byte[640 * 480 * 4];
        pixels[640 * 4] = 255;
        try
        {
            Publish(pixels, 640, 480, key);
            using (var file = MemoryMappedFile.OpenExisting(key)) using (var v = file.CreateViewAccessor())
            {
                for (int i = 1; i <= 8; i++)
                {
                    if (i > 1)
                        Publish(pixels, 640, 480, key);
                    int slot = v.ReadInt32(12 + 4 * (i % 3)) + 32;
                    Require(v.ReadInt32(4) == i && v.ReadInt32(8) == 2, "Queue state");
                    Require(v.ReadInt32(28) == 640 && v.ReadInt32(32) == 480 && v.ReadInt64(40) == 333333,
                            "Video dimensions");
                    Require(v.ReadByte(slot + 640) == 235 && v.ReadByte(slot) == 16 &&
                                v.ReadByte(slot + 640 * 480) == 128,
                            "NV12 planes");
                }
                Publish(new byte[8 * 4 * 4], 8, 4, key);
                Require(v.ReadByte(v.ReadInt32(12) + 32 + 640) == 16, "Stale letterbox");
                StopVideo();
                Require(v.ReadInt32(8) == 3, "Stream shutdown");
            }
        }
        finally
        {
            StopVideo();
        }
    }

    void CheckUdp()
    {
        using (var listener = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0))) using (
            udp = new UdpClient()) using (var image = new Bitmap(320, 240))
        {
            destination = (IPEndPoint)listener.Client.LocalEndPoint;
            listener.Client.ReceiveTimeout = 2000;
            for (int n = 0; n < 3; n++)
            {
                var px = new byte[320 * 240 * 4];
                for (int j = 0; j < (n == 2 ? 2 : 3); j++)
                    for (int k = 0; k < 9; k++)
                        px[4 * ((100 + j * 10 - n * 8 + k / 3) * 320 + 90 + j * 30 + n * 16 + k % 3)] = 255;
                Track(px, 320, 240, image);
                IPEndPoint from = null;
                var bytes = listener.Receive(ref from);
                Require(bytes.Length == 48, "Packet size");
                for (int axis = 0; axis < 6; axis++)
                {
                    double expected = n == 1 ? (axis == 3 ? 3.3 : axis == 4 ? 1.65 : 0) : 0;
                    Require(Math.Abs(BitConverter.ToDouble(bytes, axis * 8) - expected) < 0.001,
                            "Unexpected pose");
                }
            }
        }
    }
}
