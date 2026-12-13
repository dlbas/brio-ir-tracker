# BRIO IR Tracker

[![Windows build and tests](https://github.com/dlbas/brio-ir-tracker/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/dlbas/brio-ir-tracker/actions/workflows/windows.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Turn a Logitech BRIO and a three-LED headset clip into a 6DoF head tracker for
OpenTrack on Windows. The app reads the infrared stream, filters flicker and
feeds grayscale video to PointTracker through OBS Virtual Camera.

| Goal | What to run | Requirements |
| --- | --- | --- |
| Check whether the camera sees your LEDs | `BrioVideo.exe --preview` | BRIO with an accessible IR stream |
| Track head position and rotation | `BrioVideo.exe` | OBS Virtual Camera, OpenTrack and a [clip profile](profiles/) |
| Test yaw and pitch on a breadboard | `BrioVideo.exe --udp` | OpenTrack with [the UDP profile](profiles/BRIO-IR-UDP.ini) |

Download the [Windows x64 release](https://github.com/dlbas/brio-ir-tracker/releases/tag/v1.0.0) and follow the [quick start](QUICKSTART.md). The ZIP requires a separate OBS Virtual Camera installation for PointTracker.

To build from source, start with [the Windows build](#build-on-windows-x64), then [configure OpenTrack](#track-in-opentrack).
Building a clip? The [LTspice files](hardware/) let you compare LED currents before soldering.

Video stays on your PC. The app does not record frames. Other local applications
can open the virtual camera while it is running.

## Build on Windows x64

Use 64-bit PowerShell from the repository root. The build uses the .NET Framework
4.8 C# compiler under Windows and the WinRT metadata in System32. It requires no
NuGet packages or Visual Studio. The default build works offline.

~~~powershell
.\build.ps1 -Test
.\bin\BrioVideo.exe --preview
~~~

The preview should show the IR dots. Close it before starting another mode.
You need a BRIO model and driver that expose an infrared source to desktop apps.
Preview works without OBS or OpenTrack.

### Virtual camera options

If **OBS Virtual Camera** is already available in OpenTrack, use the default build.
Keep OBS's own virtual-camera output stopped. Only one producer can use the queue.
You can install [OBS Studio](https://obsproject.com/) separately or build with
the optional installer below.

1. Download the [OBS 33.0.3 Windows x64 ZIP](https://github.com/obsproject/obs-studio/releases/download/33.0.3/OBS-Studio-33.0.3-Windows-x64.zip).
2. Extract `core/win-dshow/data/obs-virtualcam-module64.dll` into a new
   `vendor` directory in this repo. Keep the filename. The build checks its SHA-256.
3. Run `.\build.ps1 -WithInstaller -Test`, then `.\bin\BrioVideo.exe`.
4. Close OpenTrack, click **Install OBS Virtual Camera (x64)** and approve the
   Windows elevation prompt. Reopen OpenTrack after installation.

The optional build embeds the DLL. Each build replaces the executable, so pass
`-WithInstaller` again to retain this feature. Registration installs the module
under `%ProgramFiles%\BrioIRVideo`. To uninstall, close camera consumers and use
**Remove virtual camera**. The app will not remove a separate OBS installation.
The [OBS module](https://github.com/obsproject/obs-studio/tree/33.0.3/plugins/win-dshow)
is third-party software. Review its [license](https://github.com/obsproject/obs-studio/blob/33.0.3/COPYING)
before redistributing a bundled build.

## Track in OpenTrack

1. Close [OpenTrack](https://github.com/opentrack/opentrack/releases). Copy the desired
   INI from `profiles` into the OpenTrack configuration folder, usually
   `Documents\opentrack-2.3`. Back up any same-named profile first.
2. Run `.\bin\BrioVideo.exe` and wait for **IR OK**. Start with **Auto** at 1x gain.
   If exposure alternates, try **Darker of two**. This mode halves the maximum frame rate.
3. Open OpenTrack, select the profile, check **PointTracker** and **OBS Virtual Camera**
   (640 x 480, 30 fps), then click **Start**. Adjust the threshold until only
   the three emitters are marked. Center in your normal seated position.

| Profile | Purpose |
| --- | --- |
| BRIO-Video-Left.ini | Middle LED on the left in the unmirrored view. Tuned yaw and pitch. |
| BRIO-Video-Right.ini | Middle LED on the right. Default response curves. |
| BRIO-IR-UDP.ini | Bench test with `--udp`. Uses no virtual camera. |

The custom model uses the middle LED as origin. Relative to it, the top and
bottom LEDs are (+20, 45, -25) and (+20, -65, -80) mm for Left. Right uses
-20 mm for both X offsets. The 78 degree FOV is an estimate. Adjust it and
calibrate the rotation center for your own camera and mounting position.

The Left curve maps 15 degrees of yaw to 66, 30 to 161 and 34 to 165,
then stays at 165. Pitch reaches 90 at 21 degrees. Edit these in OpenTrack's
Mapping window. Close OpenTrack before copying a changed profile back to Git.

## Troubleshooting

- **No IR frames** — close other camera apps, check Windows camera access for
  desktop apps and read the four capture attempts in the log. Some drivers
  advertise infrared but do not expose it when opened.
- **Virtual camera busy** — stop other producers and close camera consumers.
  Restart BrioVideo first, then OpenTrack. The output is letterboxed NV12.
- **UDP bench test** — run `.\bin\BrioVideo.exe --udp`, select BRIO-IR-UDP,
  and adjust Threshold until three dots are circled. Click Center. This mode
  converts centroid movement into yaw and pitch only, sending six doubles to
  127.0.0.1 port 4242. Losing a point sends a neutral pose.

## Development

~~~powershell
.\build.ps1 -Lint -Test
~~~

Lint runs clang-format 20.1.8 in check mode. Put it on PATH or pass
`-Formatter 'C:\path\to\clang-format.exe'`. To format, run
`clang-format -i (Get-ChildItem src/*.cs,tests/*.cs).FullName` in PowerShell.
Every build treats compiler warnings as errors. Tests use synthetic frames,
a private shared-memory queue and an ephemeral loopback UDP port. They do
not open the camera, install a driver or change your profiles.

- `src/TrackerForm.cs` owns the UI, preview and mode selection.
- `Capture.cs` and `FrameSelection.cs` handle camera startup and flicker filtering.
- `VirtualCamera.cs` writes the [OBS video queue](https://github.com/obsproject/obs-studio/blob/33.0.3/plugins/win-dshow/shared-memory-queue.c).
- `CameraSetup.cs` handles optional registration. `UdpTracker.cs` handles the bench test.
- `hardware/` contains the LTspice schematic, resistor sweep and standalone netlist.
  The original two-AA simulation defaults to 68 ohms per LED. The tested
  breadboard used 22 + 10 ohms in series per branch at regulated 3.3 V.
  The diode model is approximate. The simulated pack resistance is not a physical part.

## Continuous integration

GitHub Actions runs the [Windows workflow](.github/workflows/windows.yml) on pushes,
pull requests and manual runs. It checks formatting, builds the default x64 app
with warnings treated as errors and runs the synthetic tests. The optional OBS
installer and physical camera are outside the CI test scope.

New INI files are ignored by default. Review exported profiles for personal paths
and camera identifiers before adding them to the allowlist. Git still tracks
changes to the three existing profiles.

## License

The project is available under the [MIT License](LICENSE). The optional OBS
virtual camera module is distributed separately under its own license.
