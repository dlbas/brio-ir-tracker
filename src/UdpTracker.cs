using System;
using System.Drawing;
using System.Windows.Forms;

partial class TrackerForm
{
    System.Net.IPEndPoint destination = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 4242);
    System.Net.Sockets.UdpClient udp;
    readonly NumericUpDown threshold =
        new NumericUpDown { Minimum = 1, Maximum = 255, Value = 140, Width = 58 };
    readonly NumericUpDown sensitivity =
        new NumericUpDown { Minimum = 10, Maximum = 360, Value = 120, Width = 62 };
    readonly CheckBox reverseX = new CheckBox { Text = "Invert X", AutoSize = true };
    readonly CheckBox reverseY = new CheckBox { Text = "Invert Y", AutoSize = true };
    readonly CheckBox send = new CheckBox { Text = "UDP 4242", Checked = true, AutoSize = true };
    readonly Label state =
        new Label { Dock = DockStyle.Bottom, Height = 30, TextAlign = ContentAlignment.MiddleLeft };
    bool centered;
    double cx, cy, yaw, pitch;
    int[] queue = new int[0];
    byte[] mask = new byte[0];
    int sent;
    void SetupUdp()
    {
        udp = new System.Net.Sockets.UdpClient();
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, AutoSize = true,
                                        Padding = new Padding(3) };
        var center = new Button { Text = "Center", AutoSize = true };
        center.Click += delegate
        {
            centered = false;
        };
        bar.Controls.AddRange(new Control[] {
            new Label { Text = "Threshold", AutoSize = true, Padding = new Padding(0, 5, 0, 0) }, threshold,
            new Label { Text = "Sensitivity", AutoSize = true, Padding = new Padding(0, 5, 0, 0) },
            sensitivity, center, reverseX, reverseY, send
        });
        Controls.Add(bar);
        Controls.Add(state);
        log.Height = 78;
        send.CheckedChanged += delegate
        {
            if (!send.Checked)
                Neutral();
            else
                centered = false;
        };
        FormClosing += delegate
        {
            Neutral();
            udp.Close();
        };
    }

    void Neutral()
    {
        if (sent > 0)
        {
            try
            {
                Push(0, 0);
            }
            catch (System.Net.Sockets.SocketException)
            {
            }
            sent = 0;
        }
    }

    void Push(double horizontal, double vertical)
    {
        // OpenTrack expects six little-endian doubles: X, Y, Z, yaw, pitch, roll.
        var pose = new double[] { 0, 0, 0, horizontal, vertical, 0 };
        var bytes = new byte[48];
        Buffer.BlockCopy(pose, 0, bytes, 0, 48);
        udp.Send(bytes, 48, destination);
        sent++;
    }

    void Track(byte[] data, int w, int h, Bitmap image)
    {
        int len = w * h, cut = (int)threshold.Value;
        if (mask.Length != len)
        {
            mask = new byte[len];
            queue = new int[len];
            centered = false;
        }
        for (int j = 0; j < len; j++)
            mask[j] = (byte)(data[j * 4] >= cut ? 1 : 0);
        int n = 0;
        double x = 0, y = 0;
        using (var g = Graphics.FromImage(image)) using (var pen = new Pen(Color.Lime, 2))
        {
            for (int j = 0; j < len; j++)
            {
                if (mask[j] == 0)
                    continue;
                // Flood-fill each eight-connected component once.
                int tail = 1;
                queue[0] = j;
                mask[j] = 0;
                double sx = 0, sy = 0;
                for (int k = 0; k < tail; k++)
                {
                    int pos = queue[k], u = pos % w, v = pos / w;
                    sx += u;
                    sy += v;
                    for (int b = Math.Max(0, v - 1); b <= Math.Min(h - 1, v + 1); b++)
                        for (int a = Math.Max(0, u - 1); a <= Math.Min(w - 1, u + 1); a++)
                        {
                            int idx = b * w + a;
                            if (mask[idx] != 0)
                            {
                                mask[idx] = 0;
                                queue[tail++] = idx;
                            }
                        }
                }
                if (tail < 2 || tail > Math.Max(400, len / 100))
                    continue;
                sx /= tail;
                sy /= tail;
                x += sx;
                y += sy;
                n++;
                if (n <= 50)
                    g.DrawEllipse(pen, (float)sx - 8, (float)sy - 8, 16, 16);
            }
        }
        if (n != 3)
        {
            Neutral();
            yaw = pitch = 0;
            state.ForeColor = Color.DarkRed;
            state.Text =
                "Detected: " + n +
                " / 3    Adjust Threshold or gain until only the three LEDs are circled.    UDP paused";
            return;
        }
        x /= 3;
        y /= 3;
        if (!centered)
        {
            cx = x;
            cy = y;
            centered = true;
            yaw = pitch = 0;
        }
        double scale = (double)sensitivity.Value / w;
        yaw += 0.55 * ((x - cx) * scale * (reverseX.Checked ? -1 : 1) - yaw);
        pitch += 0.55 * ((cy - y) * scale * (reverseY.Checked ? -1 : 1) - pitch);
        if (send.Checked)
            Push(yaw, pitch);
        state.ForeColor = Color.DarkGreen;
        state.Text = string.Format("3 / 3    Yaw {0:F1}   Pitch {1:F1}    {2}    Packets: {3}", yaw, pitch,
                                   send.Checked ? "127.0.0.1:4242" : "Paused", sent);
    }
}
