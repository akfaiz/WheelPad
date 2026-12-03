<img src="assets/wheelpad.png" width="96" alt="WheelPad icon">

# WheelPad

WheelPad makes a Moza steering wheel look like an Xbox 360 controller, so you can use the wheel in PC games that support one.

![The WheelPad window](docs/screenshot.png)

## What you need

- Windows 11, 64-bit
- A Moza wheel (made with the R3 and SR-P Lite pedals)
- Moza Pit House
- Microsoft Visual C++ 2015-2022 Redistributable (x64). Most gaming PCs already have it.
- Permission to approve Windows admin prompts

## Stay safe

- **The wheel can move by itself.** Clamp the base and keep your fingers out of the spokes.
- **If the wheel jerks or spins, switch off its power.**
- Forces are off every time WheelPad starts. Begin at 5%.
- **Don't rely on WheelPad to stop the forces if it crashes or freezes.** Stay close to the wheel's power switch.
- **Don't use WheelPad in online games that may ban fake controllers.** Check the game's rules first. Your account could be at risk.

## Install

**There is no public setup file yet.** It would contain Moza's SDK files, and we found no license to share them. [Build it yourself](#for-developers), then:

1. Run `WheelPad-Setup-0.1.0.msi`.
2. Read the notice, tick the box, and click **Install**.
3. Choose **Yes** on the admin prompt.
4. Open **WheelPad** from the Start menu.

The setup file isn't signed, so Windows may show a warning.

## First use

1. Turn on the wheel and open Pit House.
2. Open WheelPad and wait for **Wheel: Connected**.
3. Turn the wheel and press the pedals. Check that the bars at the top move.
4. On the **Buttons** page, click **Set all buttons** and press the wheel buttons it asks for. Or click one button on the picture, then press a wheel button.
5. On the **Profile** page, type a name. Click **Save**.
6. Click **Start controller** and choose **Yes** on the admin prompt.
7. Start your game.

The first time you start the controller, WheelPad installs the HIDMaestro driver. See [What it adds to your PC](#what-it-adds-to-your-pc).

## Settings

| Setting | What it does |
|---|---|
| Range | How far you turn for full steering. Smaller is faster. |
| Skip game dead zone | Raise it if small turns do nothing. Lower it if the car twitches. |
| Curve | 1 is a straight line. Higher is calmer near the middle. |
| Reverse left and right | Use it if the car steers the wrong way. |
| Gas/Brake starts at | Pedal travel to ignore at the top. |
| Gas/Brake full at | Pedal travel that counts as fully pressed. |
| Stop the wheel at this range | Makes the wheel stop turning at your range. It changes a setting on the wheel, and is always off when WheelPad starts. |
| Center pull | Pulls the wheel back to the middle. Begin at 5%. |
| Smoothness | Adds resistance, so the wheel doesn't swing past the middle. Begin at 5%. |
| Game shaking | Shakes the wheel when the game vibrates the controller. The game's left motor gives a heavy shake and the right one a light shake. Begin at 5%. |
| Hands-off protection | Shows a Moza safety setting. Change it in Pit House. |
| Colors | Same as Windows, light, or dark. On the **Settings** page. |
| Game (optional) | WheelPad switches to this profile when the game is in front. Click **Browse** to pick the game, not its launcher. |

Gas is the right trigger and brake is the left trigger.

**The picture of the controller** shows what the game gets. Orange parts are active now. Parts with a dashed edge are not set.

**Pause:** press **Ctrl+Alt+P**, even while a game is in front. Every input is released and forces turn off. Press it again to resume. Forces stay off until you turn them on. If you resume while pressing the gas, the car speeds up.

**Stop the wheel at this range:** hold the wheel near the middle when you turn it on. WheelPad puts the old limit back when you turn it off or close WheelPad. After a crash, it does that the next time it starts with the wheel near the middle. You can also set the limit in Pit House.

**Profiles are saved in** `%APPDATA%\WheelPad\profiles`.

## Set up a game

1. If you use Steam, turn off **Steam Input** for the game.
2. In WheelPad, open the **Profile** page, click **Browse** and pick the game's own program, not its launcher. Click **Save**.
3. Start the game and wait until it has loaded.
4. Switch to WheelPad with Alt+Tab, click **Start controller**, and go back to the game. Start the controller after the game, not before.

WheelPad doesn't try to get around anti-cheat. If a game blocks fake controllers, it won't work there.

## If something goes wrong

| Problem | Try this |
|---|---|
| The controller restarts while you play | Let go of the gas. Everything is released, then works again after about 2 seconds. **If you keep holding the gas, the car speeds up again.** |
| Wheel not connected | Check its power and USB cable, and open Pit House. |
| Controller did not start | Click **Start controller** again and choose **Yes**. Look in `%LOCALAPPDATA%\WheelPad\logs`. |
| The game sees two controllers | Unplug other controllers and turn off Steam Input. |
| Gas or a button stays pressed | Click **Start controller** again. This clears a leftover controller. |
| The wheel still stops early after a crash | Open WheelPad and hold the wheel near the middle, or set the limit in Pit House. |
| Forces turned off with a message | Close other wheel games, then turn forces on again. |

## What it adds to your PC

**HIDMaestro driver and certificate.** They are added the first time you start the controller. Windows will trust software signed with that certificate, which lasts 10 years. Its key stays on your PC. If malware got the key, it could make its own programs look trusted.

## Uninstall

**Do these in order:**

1. Turn off **Stop the wheel at this range**, then close WheelPad.
2. Open `C:\Program Files\WheelPad\HIDMaestro`.
3. Right-click `HIDMaestroUninstall.exe` and choose **Run as administrator**. It removes the driver, certificate and key. Other apps that use HIDMaestro will lose it too.
4. Remove **WheelPad** in Windows **Settings > Apps**.

Your profiles and logs stay. Delete `%APPDATA%\WheelPad` and `%LOCALAPPDATA%\WheelPad` if you don't want them.

## For developers

You need:

- The .NET 10 SDK and PowerShell 7
- The [Moza Racing SDK](https://mozaracing.com/pages/sdk) (made with 1.0.1.8). Unzip it so `MOZA_SDK` is next to the `WheelPad` folder and `MOZA_SDK/SDK_CSharp/x64` exists.

**Don't add Moza's files to this repository or share a setup file that contains them.**

```powershell
pwsh build.ps1                      # tests and builds into dist
pwsh installer\build-installer.ps1  # builds the setup file into installer\out
dist\WheelPad.exe --sim             # runs with a pretend wheel
dotnet run --project tools\IconMaker -- assets   # draws the icon again
```

| Folder | What it has |
|---|---|
| `src/WheelPad.Core` | Mapping, profiles and force limits |
| `src/WheelPad.Moza` | Wheel reading and motor control |
| `src/WheelPad.PadHost` | Fake controller and its watcher. Runs as administrator |
| `src/WheelPad.App` | The window, made with Avalonia |
| `tests` | Automatic tests |
| `spike` | Small test programs |

## License

WheelPad's own code is under the [MIT License](LICENSE). That license does not cover the parts below.

| Part | License | In this repository? |
|---|---|---|
| [HIDMaestro](https://github.com/hifihedgehog/HIDMaestro) 2.4.2 | MIT, see [its license](lib/HIDMaestro/LICENSE) and [notices](lib/HIDMaestro/THIRD-PARTY-NOTICES.txt) | Yes |
| [Vortice.DirectInput](https://github.com/amerkoleci/Vortice.Windows) 3.8.3 | MIT | No, NuGet downloads it |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) 12.2.1 | MIT. Its parts SkiaSharp and HarfBuzzSharp are MIT, and ANGLE has its own license | No, NuGet downloads it |
| Moza SDK 1.0.1.8 | **No license found.** Get it from Moza | No |

WheelPad is not made or approved by Moza, Microsoft or any game company. All names belong to their owners.
