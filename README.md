# Universal TrackIR

Turns a Tobii Eye Tracker 5 or Tobii Tracker 6 into head tracking for any game. Your head does the big camera moves. Your eyes add a little extra when you look toward the edge of the screen. Every axis has its own sensitivity, curve, deadzone and limit sliders.

Games with head tracking support (TrackIR or FreeTrack) see it as a TrackIR. For games without that support, it can drive the mouse or a vJoy virtual joystick instead.

## Install

Download **UniversalTrackIR-Setup.exe** from the [latest release](https://github.com/pikkon38/UniversalTrackIR/releases/latest) and run it. It installs for your Windows user only (no admin prompt), adds a Start menu shortcut and, if you want one, a desktop shortcut. Remove it any time from Settings > Apps.

**Updates:** the app checks GitHub on startup. When a new version exists, an **Install vX** button appears at the top. Click it: the app downloads the new installer, runs it silently, and comes back up on the new version. Settings and profiles carry over.

Prefer no installer? The release also has a portable **UniversalTrackIR.exe**. Put it in any folder you can write to; its Install button swaps the exe in place.

## Requirements

- Windows 10 or 11, 64-bit.
- Tobii Eye Tracker 5 with **Tobii Experience**, or Tobii Tracker 6 with **Tobii Game Hub**, installed and the tracker calibrated. The app talks to the Tobii service the same way opentrack does.
- Optional: [vJoy](https://github.com/BrunnerInnovation/vJoy/releases) for the virtual joystick output.

## First-time setup

1. **Start the app.** The dot at the top turns green and says "Tobii connected". The live view shows an orange dot that follows your head.
2. **Sit how you play and look at the middle of the screen.** Press **Recenter** (default hotkey `Ctrl+Shift+F12`).
3. **Check directions.** Turn your head right: the orange dot goes right. Look up: it goes up. If a game moves the wrong way on an axis, tick **Invert** on that row.
4. **Turn on head tracking in the game.** Pick TrackIR in its settings, then launch. The status line shows "Game connected: <name>" for games that announce themselves.
5. **Tune.** See below.

## Tuning

You can only turn your head so far and still see the screen, so turning is amplified.

- **Sensitivity:** how far the view goes per degree of head turn. At 4x, turning 10° looks 40° in game. Start here.
- **Curve:** 0 (linear) moves the view at the same rate everywhere. Higher values calm the middle, for aiming and reading instruments, and speed up toward the edges so you can still check six. Turning 20° gives the same result at any curve setting.
- **Deadzone:** small movements around center are ignored, so the view holds still while you sit still.
- **Limit:** the furthest the view can go on that axis.
- **Smoothing (head):** steadier view, with a little more lag. Fast movements always come through quickly. This uses a One Euro filter.

**Eye tracking** adds an offset on top of the head. Look at the left edge and the view turns up to *Extra yaw* further. Inside the dashed box in the middle of the screen, your eyes add nothing. That way glancing at a gauge doesn't move the view. Eyes jump around a lot, so their smoothing starts higher.

**Profiles:** tune one per game. **Duplicate** copies the current profile, **Rename** names it after the game, and switching the dropdown applies it immediately.

## Which tracker

Pick yours in the **Tracker** dropdown under **Tracker placement**. The choice is saved.

- **Tobii Eye Tracker 5** sends samples at about 33 Hz and only officially sits on the bottom edge. The placement options below correct for other spots.
- **Tobii Tracker 6** tracks at 120 Hz and is made to sit on top of the monitor (or below). It doesn't run on Tobii Experience, so Stream Engine can't see it. Instead the app reads the head pose that **Tobii Game Hub** sends to OpenTrack (UDP, `127.0.0.1:4242`):
  1. In Tobii Game Hub, turn on its OpenTrack output ([Tobii's OpenTrack setup guide](https://help.tobii.com/hc/en-us/articles/28217654574865-How-to-do-Opentrack-setup-for-Tobii-Game-Hub)).
  2. Close OpenTrack if it's running: only one program can listen on that port.
  3. Pick **Tobii Tracker 6** in the app. The status line says "Tobii Game Hub connected (head only)".

  Game Hub only passes on head movement, so eye tracking is off with the Tracker 6 for now. The smoothing sliders let more through for the same setting (less lag), and a lost face is noticed sooner. Placement defaults to **On top of the monitor**: set the same placement in Game Hub and calibrate there, and the app leaves the data as is. A different port can be set as `GameHubPort` in `%APPDATA%\UniversalTrackIR\settings.json`.

The status line shows the rate actually coming in (for example "· 120 Hz"). If it doesn't match the tracker you picked, a note says so.

## Eye Tracker 5 on top of the monitor

A steering wheel or yoke can block a Tobii on the bottom edge. Move it to the top and tell the app under **Tracker placement**:

- **Above the monitor, upside down (recommended).** Stick the magnetic mount to the top edge and hang the tracker upside down, lens facing you, so it looks down at your face. Leave the display setup in Tobii Experience alone and run Tobii's calibration once. Tobii still thinks it's on the bottom edge, and that setup turned upside down lines up exactly with your real screen, so the app just flips head and gaze back. No monitor size needed.
- **Above the monitor, right side up.** Head tracking works (recenter once). The real screen is one screen height below where Tobii thinks it is, and the app shifts gaze back by that, but the tracker sees your eyes from above and often loses them. Use this only if upside down doesn't work for you.

If the green gaze dot sits a bit high or low, use the **Gaze up / down nudge** slider. Changing the placement recenters automatically.

## Outputs

| Output | Use it for | How |
|---|---|---|
| **TrackIR and FreeTrack** | Star Citizen, DCS, MSFS, IL-2, Elite Dangerous, ACC, iRacing, rFactor 2, AMS2, ETS2/ATS and [hundreds more](Native/games.csv) | On by default. Pick TrackIR in the game. |
| **Mouse look** | Games with free look on the mouse but no head tracking | Pick the game's process. The mouse only moves while that game is in front. Raise *pixels per degree* until a 90° turn of your head turns the camera 90°. |
| **vJoy** | Games that let you bind look/pan to a joystick axis | Install vJoy. Yaw, pitch and roll go to X, Y and Z. Position goes to Rx, Ry and Rz. |

**How the TrackIR output works:** games look up where TrackIR's `NPClient64.dll` lives in the registry (`HKCU\Software\NaturalPoint\NATURALPOINT\NPClient Location`). The app points that entry at its own copy, in `%LOCALAPPDATA%\UniversalTrackIR\clients`, and feeds it the pose. FreeTrack games are handled the same way. If you later run NaturalPoint's own TrackIR software, it points the registry back to its DLL. Start this app again to take it back.

## Hotkeys

| Default | Does |
|---|---|
| `Ctrl+Shift+F12` | Recenter |
| `Ctrl+Shift+F11` | Pause / resume. The view glides to center and stays there. |
| `Ctrl+Shift+F10` | Eyes on / off |

Click a hotkey in the app and press a new combo to change it. Backspace clears it. Hotkeys work while the game has focus.

## Troubleshooting

- **"No tracker found":** Make sure Tobii Experience (Eye Tracker 5) or Tobii Game Hub (Tracker 6) is running and the tracker shows as on. Unplug and replug it, then wait a few seconds. The app retries every 3 seconds.
- **Tracker 6 "Waiting for Tobii Game Hub":** Game Hub isn't sending. Make sure it's running and its OpenTrack output is on. **"Port 4242 is taken":** close OpenTrack.
- **"Head tracking isn't available":** Update Tobii Experience. If it still fails, put a newer `tobii_stream_engine.dll` (x64) in `%APPDATA%\UniversalTrackIR\`. The app uses that copy instead of the bundled one.
- **The game doesn't react:** Turn on TrackIR in the game's options. Close NaturalPoint TrackIR software if it's running. Leave **Run TrackIR.exe stand-in** ticked, because some games only enable head tracking when they see it.
- **The view drifts:** Recenter. Raise the deadzone a little if it creeps when you sit still.
- **The view jitters:** Raise head smoothing, or raise curve so the middle is calmer.
- **An axis is backwards in one game:** Duplicate the profile for that game and tick **Invert** on that axis.

## Building from source

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).

Double-click **`Update.bat`**. It builds the source in this folder, installs it to `%LOCALAPPDATA%\UniversalTrackIR\app`, creates Start menu and Desktop shortcuts, and relaunches the app. If a build fails, the installed version is left alone and the output goes to `build-log.txt`.

Settings and profiles live in `%APPDATA%\UniversalTrackIR\settings.json`. Neither updates nor rebuilds touch them.

## Releasing a new version

1. Bump `<Version>` in `UniversalTrackIR.csproj`.
2. Commit and push to `main`. GitHub Actions compiles every push.
3. **Actions > Build > Run workflow**, enter a tag like `v0.2.0`, and run it. Actions builds `UniversalTrackIR-Setup.exe` (Inno Setup, script in `installer/`) and the portable `UniversalTrackIR.exe`, and attaches both to a new release. Every running copy offers the update on its next launch.

## Credits

See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). The TrackIR and FreeTrack client DLLs and the game list come from [opentrack](https://github.com/opentrack/opentrack). Head pose and gaze come from Tobii Stream Engine.
