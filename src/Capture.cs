using System;
using System.Linq;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;

partial class TrackerForm
{
    async void Open(object sender, EventArgs args)
    {
        try
        {
            var q = MediaFrameSourceGroup.FindAllAsync();
            while (q.Status == Windows.Foundation.AsyncStatus.Started)
                await System.Threading.Tasks.Task.Delay(30);
            var groups = q.GetResults();
            var group = groups.FirstOrDefault(
                g => g.DisplayName.ToUpperInvariant().Contains("BRIO") &&
                     g.SourceInfos.Any(s => s.SourceKind == MediaFrameSourceKind.Infrared));
            if (group == null)
                throw new Exception("No BRIO infrared source detected.");
            var ir = group.SourceInfos.First(s => s.SourceKind == MediaFrameSourceKind.Infrared);
            log.AppendText(
                "Advertised: " + string.Join(", ", group.SourceInfos.Select(s => s.SourceKind.ToString())) +
                Environment.NewLine);
            // Try exclusive and shared capture by source group, then by device ID.
            for (int n = 0; n < 4; n++)
            {
                if (IsDisposed)
                    return;
                try
                {
                    var cfg = new MediaCaptureInitializationSettings {
                        StreamingCaptureMode = StreamingCaptureMode.Video,
                        MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                        SharingMode = n % 2 == 0 ? MediaCaptureSharingMode.ExclusiveControl
                                                 : MediaCaptureSharingMode.SharedReadOnly
                    };
                    if (n < 2)
                        cfg.SourceGroup = group;
                    else
                        cfg.VideoDeviceId = ir.DeviceInformation.Id;
                    log.AppendText((n < 2 ? "Group " : "Device ") + cfg.SharingMode + ": ");
                    cam = new MediaCapture();
                    var init = cam.InitializeAsync(cfg);
                    while (init.Status == Windows.Foundation.AsyncStatus.Started)
                        await System.Threading.Tasks.Task.Delay(30);
                    init.GetResults();
                    if (IsDisposed)
                        return;
                    var sources = cam.FrameSources.Values.ToArray();
                    log.AppendText(string.Join(", ", sources.Select(s => s.Info.SourceKind.ToString())) +
                                   " (" + sources.Length + ") ");
                    var src = sources.FirstOrDefault(s => s.Info.SourceKind == MediaFrameSourceKind.Infrared);
                    if (src == null)
                        throw new Exception("IR unavailable");
                    var create = cam.CreateFrameReaderAsync(src);
                    while (create.Status == Windows.Foundation.AsyncStatus.Started)
                        await System.Threading.Tasks.Task.Delay(30);
                    reader = create.GetResults();
                    var start = reader.StartAsync();
                    while (start.Status == Windows.Foundation.AsyncStatus.Started)
                        await System.Threading.Tasks.Task.Delay(30);
                    var status = start.GetResults();
                    if (status != MediaFrameReaderStartStatus.Success)
                        throw new Exception(status.ToString());
                    for (int j = 0; j < 60; j++)
                    {
                        await System.Threading.Tasks.Task.Delay(50);
                        if (IsDisposed)
                            return;
                        using (var frame = reader.TryAcquireLatestFrame())
                        {
                            if (frame == null)
                                continue;
                            log.AppendText("IR OK" + Environment.NewLine);
                            timer.Start();
                            return;
                        }
                    }
                    throw new Exception("No frames in 3 s");
                }
                catch (Exception ex)
                {
                    if (IsDisposed)
                        return;
                    log.AppendText(ex.HResult.ToString("X8") + " " + ex.Message.Trim() + Environment.NewLine);
                    if (reader != null)
                    {
                        reader.Dispose();
                        reader = null;
                    }
                    if (cam != null)
                    {
                        cam.Dispose();
                        cam = null;
                    }
                }
            }
            info.Text = "No IR frames. Copy the diagnostics above (Ctrl+A, Ctrl+C).";
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }
}
