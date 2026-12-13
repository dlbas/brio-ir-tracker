using System.Windows.Forms;

partial class TrackerForm
{
    ComboBox mode = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    int count, on, off, received;
    byte[] prev;
    double prevMean;
    int lastOn = -100, lastOff = -100;
    System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    int shown;
    double fps;
    bool SelectFrame(ref byte[] px, double mean, int flag)
    {
        received++;
        if (flag == 1)
        {
            lastOn = received;
            on++;
        }
        if (flag == 0)
        {
            lastOff = received;
            off++;
        }
        int m = mode.SelectedIndex;
        // Some BRIO drivers report a constant flag. Fall back to comparing pairs.
        bool tagged = received - lastOn < 24 && received - lastOff < 24 && flag >= 0;
        if (m == 0)
            m = tagged ? 1 : 2;
        if (m == 1 || m == 3)
        {
            prev = null;
            if (flag < 0 || flag != (m == 1 ? 0 : 1))
                return false;
        }
        else if (m == 2 || m == 4)
        {
            if (prev == null || prev.Length != px.Length)
            {
                prev = px;
                prevMean = mean;
                return false;
            }
            if (m == 2 ? prevMean < mean : prevMean > mean)
                px = prev;
            prev = null;
        }
        else
            prev = null;
        return true;
    }
}
