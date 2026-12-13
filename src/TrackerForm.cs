using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;

using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Graphics.Imaging;

partial class TrackerForm : Form
{
    TextBox log = new TextBox { Dock = DockStyle.Bottom, Multiline = true, ReadOnly = true, Height = 150,
                                ScrollBars = ScrollBars.Vertical };
    MediaCapture cam;
    MediaFrameReader reader;
    Timer timer = new Timer { Interval = 10 };
    PictureBox view =
        new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
    Label info = new Label { Dock = DockStyle.Bottom, Height = 65, Text = "Opening BRIO infrared stream..." };
    TrackBar gain = new TrackBar { Dock = DockStyle.Top, Minimum = 1, Maximum = 16, Value = 1 };
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 1 && (args[0] == "--install" || args[0] == "--remove"))
        {
            Environment.ExitCode = Install(args[0] == "--remove");
            return;
        }
        Application.EnableVisualStyles();
        if (args.Length > 1 || (args.Length == 1 && args[0] != "--udp" && args[0] != "--preview"))
        {
            MessageBox.Show("Usage: BrioVideo.exe [--preview | --udp]");
            return;
        }
        Application.Run(new TrackerForm(args.FirstOrDefault()));
    }

    readonly string output;
    TrackerForm(string selected)
    {
        output = selected;
        Text = "BRIO Video | OBS Virtual Camera 640x480 | Digital gain 1-16x";
        ClientSize = new Size(800, 650);
        Controls.Add(view);
        Controls.Add(log);
        Controls.Add(info);
        Controls.Add(gain);
        Controls.Add(mode);
        mode.Items.AddRange(new object[] { "Auto - prefer IR light OFF", "IR light OFF frames",
                                           "Darker of two", "IR light ON frames", "Brighter of two",
                                           "All frames (raw)" });
        mode.SelectedIndex = 0;
        mode.SelectedIndexChanged += delegate
        {
            prev = null;
        };
        if (output == null)
            SetupVideo();
        else if (output == "--udp")
        {
            Text = "BRIO | UDP bench test";
            SetupUdp();
        }
        else
            Text = "BRIO | Preview";
        Shown += Open;
        timer.Tick += Draw;
        FormClosed += delegate
        {
            timer.Stop();
            StopVideo();
            if (view.Image != null)
                view.Image.Dispose();
            if (reader != null)
                reader.Dispose();
            if (cam != null)
                cam.Dispose();
        };
    }

    void Fail(Exception e)
    {
        timer.Stop();
        StopVideo();
        if (output == "--udp")
            Neutral();
        info.Text = string.Format("Capture failed 0x{0:X8}  {1}", e.HResult, e.Message);
        Console.WriteLine(info.Text);
    }

    void Draw(object sender, EventArgs args)
    {
        try
        {
            using (var f = reader.TryAcquireLatestFrame())
            {
                if (f == null)
                    return;
                using (var raw = f.VideoMediaFrame.SoftwareBitmap)
                {
                    if (raw == null)
                        throw new Exception("No CPU bitmap");
                    using (var b =
                               SoftwareBitmap.Convert(raw, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore))
                    {
                        int w = b.PixelWidth, h = b.PixelHeight, peak = 0, k = gain.Value;
                        byte[] pixels = new byte[w * h * 4];
                        var buf = new Windows.Storage.Streams.Buffer((uint)pixels.Length);
                        b.CopyToBuffer(buf);
                        using (var dr = Windows.Storage.Streams.DataReader.FromBuffer(buf))
                            dr.ReadBytes(pixels);
                        int flag = -1;
                        try
                        {
                            var ir = f.VideoMediaFrame.InfraredMediaFrame;
                            if (ir != null)
                                flag = ir.IsIlluminated ? 1 : 0;
                        }
                        catch (COMException)
                        { /* Some camera drivers omit illumination metadata. */
                        }
                        double sum = 0;
                        int samples = 0;
                        for (int y = 0; y < h; y += 8)
                            for (int x = 0; x < w; x += 8)
                            {
                                sum += pixels[(y * w + x) * 4];
                                samples++;
                            }
                        if (!SelectFrame(ref pixels, sum / samples, flag))
                        {
                            if (received % 20 == 0 && shown == 0)
                                info.Text = "Waiting for selected frames. Try Darker of two. ON " + on +
                                            " OFF " + off;
                            return;
                        }
                        shown++;
                        if (clock.ElapsedMilliseconds >= 1500)
                        {
                            fps = shown * 1000.0 / clock.ElapsedMilliseconds;
                            clock.Restart();
                            shown = 0;
                        }
                        for (int i = 0; i < pixels.Length; i += 4)
                        {
                            int v = pixels[i];
                            peak = Math.Max(peak, v);
                            pixels[i] = pixels[i + 1] = pixels[i + 2] = (byte)Math.Min(255, k * v);
                        }
                        if (output == null)
                            Publish(pixels, w, h);
                        var image = new Bitmap(w, h, PixelFormat.Format32bppRgb);
                        var bits = image.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly,
                                                  image.PixelFormat);
                        Marshal.Copy(pixels, 0, bits.Scan0, pixels.Length);
                        image.UnlockBits(bits);
                        if (output == "--udp")
                            Track(pixels, w, h, image);
                        var old = view.Image;
                        view.Image = image;
                        if (old != null)
                            old.Dispose();
                        info.Text =
                            string.Format("BRIO Infrared   {0} x {1}   Frame {2}   Peak {3}/255   Gain {4}x",
                                          w, h, ++count, peak, k) +
                            Environment.NewLine +
                            string.Format("IR {0:F1} fps    IR tags ON {1}   OFF {2}   Total {3}", fps, on,
                                          off, received);
                    }
                }
            }
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }
}
