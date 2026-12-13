using System;

partial class TrackerForm
{
    // OBS shared queue: 96-byte aligned header and three timestamped NV12 frames.
    const int W = 640, H = 480, FrameBytes = W * H * 3 / 2, Stride = FrameBytes + 32;
    System.IO.MemoryMappedFiles.MemoryMappedFile map;
    System.IO.MemoryMappedFiles.MemoryMappedViewAccessor mem;
    byte[] nv = new byte[FrameBytes];
    int seq;
    const string QueueName = "OBSVirtualCamVideo";
    void Publish(byte[] px, int w, int h, string queueName = QueueName)
    {
        if (map == null)
        {
            map = System.IO.MemoryMappedFiles.MemoryMappedFile.CreateNew(queueName, 96 + 3 * Stride);
            mem = map.CreateViewAccessor();
            mem.Write(8, 1);
            for (int i = 0; i < 3; i++)
                mem.Write(12 + 4 * i, 96 + i * Stride);
            mem.Write(28, W);
            mem.Write(32, H);
            mem.Write(40, 333333L);
            for (int i = 0; i < FrameBytes; i++)
                nv[i] = (byte)(i < W * H ? 16 : 128);
        }
        if (w * H != h * W)
            for (int i = 0; i < W * H; i++)
                nv[i] = 16;
        double scale = Math.Min((double)W / w, (double)H / h);
        int a = Math.Min(W, (int)Math.Round(w * scale)), b = Math.Min(H, (int)Math.Round(h * scale));
        for (int y = 0; y < b; y++)
        {
            int row = (y * h / b) * w, dst = ((H - b) / 2 + y) * W + (W - a) / 2;
            for (int x = 0; x < a; x++)
                nv[dst + x] = (byte)(16 + (219 * px[4 * (row + x * w / a)] + 127) / 255);
        }
        // Commit read_idx only after the entire frame is visible to consumers.
        int slot = 96 + (++seq % 3) * Stride;
        mem.Write(0, seq);
        mem.Write(slot, (long)(System.Diagnostics.Stopwatch.GetTimestamp() *
                               (1e9 / System.Diagnostics.Stopwatch.Frequency)));
        mem.WriteArray(slot + 32, nv, 0, FrameBytes);
        System.Threading.Thread.MemoryBarrier();
        mem.Write(4, seq);
        mem.Write(8, 2);
    }

    void StopVideo()
    {
        if (mem != null)
        {
            mem.Write(8, 3);
            mem.Dispose();
            mem = null;
        }
        if (map != null)
        {
            map.Dispose();
            map = null;
        }
    }
}
