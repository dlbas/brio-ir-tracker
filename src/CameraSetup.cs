using System;
using System.Windows.Forms;

partial class TrackerForm
{
    const string cls = @"CLSID\{A3FCE0F5-3493-419F-958A-ABA1250EC20B}\InprocServer32";
    const string dll = "obs-virtualcam-module64.dll";
    static readonly string path = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "BrioIRVideo", dll);
    static string Registered()
    {
        return Microsoft.Win32.Registry.GetValue(@"HKEY_CLASSES_ROOT\" + cls, "", null) as string;
    }

    static int Install(bool remove)
    {
        try
        {
            string old = Registered();
            if (old != null && !String.Equals(old, path, StringComparison.OrdinalIgnoreCase))
                throw new Exception("Another OBS installation owns the camera.");
            if (remove && old == null)
                return 0;
            if (!remove)
            {
                if (typeof(TrackerForm).Assembly.GetManifestResourceInfo(dll) == null)
                    throw new InvalidOperationException("Build with -WithInstaller first.");
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                if (!System.IO.File.Exists(path))
                {
                    using (var src = typeof(TrackerForm).Assembly.GetManifestResourceStream(dll))
                    {
                        using (var dest = System.IO.File.Open(path, System.IO.FileMode.CreateNew))
                        {
                            src.CopyTo(dest);
                        }
                    }
                }
            }

            // Hold the verified module open until registration finishes.
            using (var file = System.IO.File.OpenRead(path))
            {
                const string digest = "CD6585BC6BAF4189CA77D8E57E8B18482F31FCCEF1CF7722159CD179DFCA9311";
                using (var sha = System.Security.Cryptography.SHA256.Create())
                {
                    if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") != digest)
                        throw new InvalidOperationException("Unexpected module hash");
                }
                string tool = System.IO.Path.Combine(Environment.SystemDirectory, "regsvr32.exe");
                string arguments = (remove ? "/u " : "") + "/s \"" + path + "\"";
                using (var process = System.Diagnostics.Process.Start(tool, arguments))
                {
                    process.WaitForExit();
                    if (process.ExitCode != 0 || (Registered() != null) == remove)
                        throw new InvalidOperationException("Registration failed. Code " + process.ExitCode);
                }
            }
            if (remove)
                System.IO.File.Delete(path);
            return 0;
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message);
            return 1;
        }
    }

    Button setup = new Button { Dock = DockStyle.Top, Height = 34 };
    void RefreshButton()
    {
        var reg = Registered();
        bool own = String.Equals(reg, path, StringComparison.OrdinalIgnoreCase);
        if (reg == null && typeof(TrackerForm).Assembly.GetManifestResourceInfo(dll) == null)
        {
            setup.Enabled = false;
            setup.Text = "Install OBS Virtual Camera separately or build with -WithInstaller";
            return;
        }
        setup.Enabled = reg == null || own;
        setup.Text = own           ? "Remove virtual camera (close OpenTrack first)"
                     : reg == null ? "Install OBS Virtual Camera (x64)"
                                   : "OBS Virtual Camera already installed";
    }

    void SetupVideo()
    {
        Controls.Add(setup);
        RefreshButton();
        setup.Click += delegate
        {
            try
            {
                bool remove = Registered() != null;
                var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    Application.ExecutablePath, remove ? "--remove" : "--install") { UseShellExecute = true,
                                                                                     Verb = "runas" });
                p.WaitForExit();
                RefreshButton();
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message);
            }
        };
    }
}
