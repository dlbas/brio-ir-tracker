# BRIO IR Tracker 1.0.0 for Windows x64

Extract the ZIP before launching BrioVideo.exe. The app is unsigned.
You need a BRIO driver that exposes infrared frames to desktop apps.

1. To test the camera alone, open PowerShell in this folder and run
   `.\BrioVideo.exe --preview`. Point the clip at the BRIO. Start with Auto
   and 1x gain. If the image flickers, select Darker of two. Close preview.
2. Install [OpenTrack](https://github.com/opentrack/opentrack/releases)
   and [OBS Studio](https://obsproject.com/) with OBS Virtual Camera.
   Leave OBS Studio closed. The ZIP does not include the virtual camera driver.
3. With OpenTrack closed, copy one INI from profiles into your OpenTrack
   configuration folder, usually Documents\opentrack-2.3. Back up any matching
   file first. Choose Left if the middle LED appears on the left in the
   unmirrored image, otherwise choose Right. The Left preset has tuned curves.
4. Launch BrioVideo.exe and wait for IR OK. Keep it running. In OpenTrack,
   select the copied profile, PointTracker and OBS Virtual Camera, then Start.
   Adjust the threshold until three points appear and center the view.

The profiles assume a particular three-LED clip. For dimensions, calibration
and the optional two-axis UDP test, see the
[versioned guide](https://github.com/dlbas/brio-ir-tracker/blob/v1.0.0/README.md).

Other local apps can access the virtual camera while it is running.
