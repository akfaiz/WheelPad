<div align="center">

<img src="assets/wheelpad.png" width="96" alt="WheelPad icon">

# WheelPad

**Your Moza wheel, ready for gamepad games.**

[![CI](https://github.com/akfaiz/WheelPad/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/akfaiz/WheelPad/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](#license)
![Windows 11, 64-bit](https://img.shields.io/badge/Windows%2011-64--bit-0078D4)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)

</div>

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
- Know how to stop them before you turn them on. See [Wheel forces](#wheel-forces).
- **Don't rely on WheelPad to stop the forces if it crashes or freezes.** Stay close to the wheel's power switch.
- **Don't use WheelPad in online games that may ban fake controllers.** Check the game's rules first. Your account could be at risk.

## Install

1. Download the newest `WheelPad-Setup` file from [Releases](https://github.com/akfaiz/WheelPad/releases/latest) and run it. Or [build it yourself](https://github.com/akfaiz/WheelPad/blob/main/CONTRIBUTING.md#build).
2. Read the notice, tick the box, and click **Install**.
3. Choose **Yes** on the admin prompt.
4. Open **WheelPad** from the Start menu.

The setup file isn't signed, so Windows may show a warning.

## First use

1. Turn on the wheel and open Pit House.
2. Open WheelPad and wait for **Wheel: Connected**.
3. Turn the wheel and press the pedals. Check that the bars at the top move.
4. On the **Buttons** page, click **Set all buttons** and press the wheel buttons it asks for. Or click one button on the picture, then press a wheel button.
5. On the **Profile** page, type a name. Then click **Save** at the top.
6. Start your game and wait until it has loaded.
7. Switch back to WheelPad, click **Start controller** and choose **Yes** on the admin prompt.
8. Go back to your game.

The line near the top of the window tells you what to do next.

The first time you start the controller, WheelPad installs the HIDMaestro driver. See [What it adds to your PC](#what-it-adds-to-your-pc).

## Set up a game

1. If you use Steam, turn off **Steam Input** for the game.
2. In WheelPad, open the **Profile** page, click **Browse** and pick the game's own program, not its launcher. Click **Save**.
3. Start the game and wait until it has loaded.
4. Switch to WheelPad with Alt+Tab, click **Start controller**, and go back to the game. Start the controller after the game, not before.

WheelPad doesn't try to get around anti-cheat. If a game blocks fake controllers, it won't work there.

## Wheel forces

Forces are optional. They are off every time WheelPad starts. In a new profile, Center pull, Smoothness and Game shaking are 0%.

**Turn them on:**

1. Keep your fingers out of the spokes and stay close to the wheel's power switch.
2. On the **Forces** page, set a strength to 5%.
3. Tick **Turn on wheel forces**, read the question, and choose **Yes**.

**Stop them** in any of these ways:

- Click **Stop forces (Esc)** or press **Esc**. Esc works only while WheelPad is in front.
- Press **Ctrl+Alt+P** or click **Pause**. The keys also work while a game is in front. This [pauses](#pause) every input too.
- Untick **Turn on wheel forces**, or close WheelPad.

If the wheel jerks or spins, don't wait for these. Switch off its power.

All forces together never go above 30% of the motor's strength.

| Setting | What it does |
|---|---|
| Center pull | Pulls the wheel back to the middle. Begin at 5%. |
| Center pull full at | How far you turn before the pull reaches its strength, as a part of the way to the wheel's stop. Smaller is firmer near the middle, but the wheel may swing. |
| Smoothness | Adds resistance, so the wheel doesn't swing past the middle. Begin at 5%. |
| Game shaking | Shakes the wheel when the game vibrates the controller, so the controller must be started. The game's left motor gives a heavy shake and the right one a light shake. Begin at 5%. |
| Light shaking | How much of Game shaking the light shake gets. Lower it if the buzz feels wrong. |

The **Forces** page also shows the wheel's own hands-off protection and force feedback strength. It warns you if protection is off, force is reversed, or strength is 0%. Change these in Pit House.

## Steering and pedals

Changes work right away. Click **Save** to keep them.

### Steering page

| Setting | What it does |
|---|---|
| Range | How far you turn for full steering. Smaller is faster. |
| Skip game dead zone | Raise it if small turns do nothing. Lower it if the car twitches. |
| Curve | 1 is a straight line. Higher is calmer near the middle. |
| Reverse left and right | Use it if the car steers the wrong way. |

### Pedals page

Gas is the right trigger and brake is the left trigger. Gas, brake, clutch and handbrake each have these settings:

| Setting | What it does |
|---|---|
| Starts at | Travel to ignore at the top. |
| Full at | Travel that counts as fully pressed. |
| Skips dead zone | Raise it if the first part of the pedal does nothing in the game. Lower it if a light touch does too much. |
| Curve | 1 is a straight line. Higher is gentler at first. |

### Clutch and handbrake

An Xbox controller has no clutch or handbrake pedal, so WheelPad can push a stick instead. Under **Clutch pushes** or **Handbrake pushes**, pick a stick direction, then set the same direction in your game. Their other settings work only when this isn't **Off**.

- This works only in games that let you choose a stick direction for the clutch or handbrake.
- The left stick can disturb steering in some games, and the right stick can move the camera.
- If both push the same way, the one pressed further wins.

**Clutch:** you can also set it as a button on the **Buttons** page. It counts as pressed past the halfway point.

**Handbrake:** pushing a stick needs a handbrake that tells how far it is pulled. It still presses its button too, past the halfway point. To send only the stick, clear the handbrake on the **Buttons** page.

## Buttons

The picture on the **Buttons** page shows what the game gets. The top part is the controller's top edge, with the bumpers and the triggers behind them. Below it is the face. Orange parts are active now. Parts with a dashed edge are not set.

**Guide** is the Xbox logo button. Windows and Steam may use it, but most games can't see it.

### Look and walk

| Buttons | What they push | Good to know |
|---|---|---|
| Look up, down, left, right | Right stick | Most games use it to move the camera. |
| Walk forward, back, left, right | Left stick | For games where you also walk. |

Both always push the stick fully. To use the wheel's D-pad for them, also clear the D-pad rows, or the game gets both.

The left stick is also the steering. While you hold a Walk button the wheel does not steer, so a turned wheel can't make you walk sideways. When you let go, the wheel steers again. Don't set Walk buttons you might press while driving.

### Combination keys

Combination keys let one wheel button do two jobs.

1. At the bottom of the **Buttons** page, add a key. You can add up to 4.
2. Click a button on the picture or in a list.
3. Hold the key and press another wheel button.

The row then shows something like **Key 1 + Button 3**. That wheel button alone still sends its own button. It sends the combination only while the key is held.

A key sends nothing by itself, so a wheel button can't be a key and a normal button at the same time. The clutch pedal can be a key too. It counts as held past the halfway point.

## Profiles

A profile holds your buttons, steering, pedals and force strengths. It does not turn forces on.

- **Game (optional)**, on the **Profile** page: WheelPad switches to this profile when the game is in front. Click **Browse** to pick the game, not its launcher.
- **Export and Import**, on the **Profile** page: save a profile as a file or add one from a file, for example to share it. Export saves the settings as they are now, even before you click **Save**. An imported profile whose name is in use gets a number. If another profile already has its game, the game is left out.
- **What the game gets**, on the **Profile** page: the last 5 seconds of steering, gas and brake, as the game gets them.
- Profiles are saved in `%APPDATA%\WheelPad\profiles`.

The **Settings** page has the colors (same as Windows, light or dark) and the language (same as Windows, English or Bahasa Indonesia).

## Pause

Press **Ctrl+Alt+P**, even while a game is in front. Every input is released and forces turn off. Press it again to resume. Forces stay off until you turn them on. **If you resume while pressing the gas, the car speeds up.**

If another program uses these keys, WheelPad tells you. Use the **Pause** button instead.

## Hide the real wheel

A game may see both your wheel and the fake controller. WheelPad can hide the wheel with [HidHide](https://github.com/nefarius/HidHide), which you install yourself.

1. Install HidHide and restart Windows.
2. Open **HidHide Configuration Client**, tick **Enable device hiding**, and close it.
3. Turn on the wheel and open Pit House.
4. In WheelPad, open the **Settings** page and tick **Hide the real wheel from games**.
5. Start your game after the wheel is hidden. A game that was already open still sees it.

The wheel is hidden only while WheelPad is open. It comes back when WheelPad closes, even after a crash, because WheelPad uses HidHide's list for the running program only. WheelPad and Pit House still see it. Other programs don't, including games that use the wheel directly.

If Pit House loses the wheel, untick the box, then restart Pit House.

## If something goes wrong

| Problem | Try this |
|---|---|
| The controller restarts while you play | Let go of the gas. Everything is released, then works again after about 2 seconds. **If you keep holding the gas, the car speeds up again.** |
| Wheel not connected | Check its power and USB cable, and open Pit House. |
| Controller did not start | Click **Start controller** again and choose **Yes**. Look in `%LOCALAPPDATA%\WheelPad\logs`. |
| The game sees two controllers | Unplug other controllers and turn off Steam Input. If one of them is your wheel, [hide it](#hide-the-real-wheel). |
| Gas or a button stays pressed | Click **Stop controller**, then **Start controller**. If the button already says **Start controller**, just click it. This clears a leftover controller. |
| Forces turned off with a message | Close other wheel games, then turn forces on again. |

## What it adds to your PC

**HidHide's allowed programs.** If you hide the real wheel, WheelPad adds itself and Pit House to HidHide's list of allowed programs. They stay there. Remove them in HidHide Configuration Client if you like.

**HIDMaestro driver and certificate.** They are added the first time you start the controller. Windows will trust software signed with that certificate, which lasts 10 years. Its key stays on your PC. If malware got the key, it could make its own programs look trusted.

## Uninstall

**Do these in order:**

1. Close WheelPad.
2. Open `C:\Program Files\WheelPad\HIDMaestro`.
3. Right-click `HIDMaestroUninstall.exe` and choose **Run as administrator**. It removes the driver, certificate and key. Other apps that use HIDMaestro will lose it too.
4. Remove **WheelPad** in Windows **Settings > Apps**.

Your profiles and logs stay. Delete `%APPDATA%\WheelPad` and `%LOCALAPPDATA%\WheelPad` if you don't want them.

## For developers

See [CONTRIBUTING.md](https://github.com/akfaiz/WheelPad/blob/main/CONTRIBUTING.md). Changes are in [CHANGELOG.md](https://github.com/akfaiz/WheelPad/blob/main/CHANGELOG.md).

## License

WheelPad's own code is under the [MIT License](LICENSE). That license does not cover the parts below.

| Part | License | In this repository? |
|---|---|---|
| [HIDMaestro](https://github.com/hifihedgehog/HIDMaestro) 2.4.2 | MIT, see [its license](https://github.com/akfaiz/WheelPad/blob/main/lib/HIDMaestro/LICENSE) and [notices](https://github.com/akfaiz/WheelPad/blob/main/lib/HIDMaestro/THIRD-PARTY-NOTICES.txt) | Yes |
| [Vortice.DirectInput](https://github.com/amerkoleci/Vortice.Windows) 3.8.3 | MIT | No, NuGet downloads it |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) 12.2.1 | MIT. Its parts SkiaSharp and HarfBuzzSharp are MIT, and ANGLE has its own license | No, NuGet downloads it |
| [Microsoft .NET](https://github.com/dotnet/core) runtime 10 | Mostly MIT. Some Windows files are under the .NET Library License, see [Windows license information](https://github.com/dotnet/core/blob/main/license-information-windows.md) | No, the build adds it to the setup file |
| [Moza SDK](https://mozaracing.com/pages/sdk) 1.0.1.8 | Belongs to Gudsen (Moza Racing). **No license found**, see [the notice](https://github.com/akfaiz/WheelPad/blob/main/lib/MozaSDK/NOTICE.txt). It came with the [licenses of OpenSSL, libcoap and nanoCBOR](https://github.com/akfaiz/WheelPad/tree/main/lib/MozaSDK/Licenses) | Yes |

WheelPad is not made or approved by Moza, Microsoft or any game company. All names belong to their owners.
