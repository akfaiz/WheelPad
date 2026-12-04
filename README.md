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

1. Download the newest `WheelPad-Setup` file from [Releases](../../releases/latest) and run it. Or [build it yourself](CONTRIBUTING.md#build).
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
| Clutch pushes | Off, or the stick direction the clutch pushes. In your game, set that direction as the clutch. |
| Handbrake pushes | Off, or the stick direction the handbrake pushes. In your game, set that direction as the handbrake. |
| Gas/Brake/Clutch/Handbrake starts at | Travel to ignore at the top. |
| Gas/Brake/Clutch/Handbrake full at | Travel that counts as fully pressed. |
| Gas/Brake/Clutch/Handbrake curve | 1 is a straight line. Higher is gentler at first. |
| Gas/Brake/Clutch/Handbrake skips dead zone | Raise it if the first part of the pedal does nothing in the game. Lower it if a light touch does too much. |
| Center pull | Pulls the wheel back to the middle. Begin at 5%. |
| Center pull full at | How far you turn before the pull reaches its strength, as a part of the way to the wheel's stop. Smaller is firmer near the middle, but the wheel may swing. |
| Smoothness | Adds resistance, so the wheel doesn't swing past the middle. Begin at 5%. |
| Game shaking | Shakes the wheel when the game vibrates the controller. The game's left motor gives a heavy shake and the right one a light shake. Begin at 5%. |
| Light shaking | How much of Game shaking the light shake gets. Lower it if the buzz feels wrong. |
| Hands-off protection, force feedback strength | Show settings on the wheel itself, and warn you about hands-off protection that is off, reversed force, or 0% strength. Change them in Pit House. |
| Colors | Same as Windows, light, or dark. On the **Settings** page. |
| Language | Same as Windows, English, or Bahasa Indonesia. On the **Settings** page. |
| Game (optional) | WheelPad switches to this profile when the game is in front. Click **Browse** to pick the game, not its launcher. |

Gas is the right trigger and brake is the left trigger.

**Clutch:** an Xbox controller has no clutch, so WheelPad can push a stick instead. This works only in games that let you choose a stick direction as the clutch. The left stick can disturb steering in some games, and the right stick can move the camera. You can still set the clutch as a button on the **Buttons** page. It counts as pressed past the halfway point.

**Handbrake:** like the clutch, the handbrake can push a stick gradually. This needs a handbrake that tells how far it is pulled. It still presses its button too, past the halfway point. To send only the stick, clear the handbrake on the **Buttons** page. If the clutch and handbrake push the same way, the one pressed further wins.

**Look up, down, left and right** on the **Buttons** page let wheel buttons push the right stick. Most games use it to move the camera. It always pushes fully. To use the wheel's D-pad for this, also clear the D-pad rows, or the game gets both.

**Walk forward, back, left and right** on the **Buttons** page let wheel buttons push the left stick, for games where you also walk. It always pushes fully. The left stick is also the steering, so while you hold a Walk button the wheel does not steer, and a turned wheel can't make you walk sideways. When you let go, the wheel steers again. Don't set Walk buttons you might press while driving.

**Combination keys** at the bottom of the **Buttons** page let one wheel button do two jobs. Add up to 4 keys. A key sends nothing by itself, so a wheel button can't be a key and a normal button at the same time. To set a combination, click a button on the picture or in a list, then hold a key and press another wheel button. The row then shows something like **Key 1 + Button 3**. That wheel button alone still sends its own button. Only while the key is held does it send the combination. The clutch pedal can be a key too: it counts as held past the halfway point.

**Guide** is the Xbox logo button. Windows and Steam may use it, but most games can't see it.

**The picture of the controller** shows what the game gets. The top part is the controller's top edge, with the bumpers and the triggers behind them. Below it is the face. Orange parts are active now. Parts with a dashed edge are not set.

**Pause:** press **Ctrl+Alt+P**, even while a game is in front. Every input is released and forces turn off. Press it again to resume. Forces stay off until you turn them on. If you resume while pressing the gas, the car speeds up.

**Profiles are saved in** `%APPDATA%\WheelPad\profiles`.

**Export and Import** on the **Profile** page save a profile as a file and add one from a file, for example to share it. Export saves the settings as they are now, even before you click **Save**. An imported profile whose name is in use gets a number. If another profile already has its game, the game is left out.

**What the game gets** on the **Profile** page shows the last 5 seconds of steering, gas and brake, as the game gets them.

## Hide the real wheel

A game may see both your wheel and the fake controller. WheelPad can hide the wheel with [HidHide](https://github.com/nefarius/HidHide), which you install yourself.

1. Install HidHide and restart Windows.
2. Open **HidHide Configuration Client**, tick **Enable device hiding**, and close it.
3. Turn on the wheel and open Pit House.
4. In WheelPad, open the **Settings** page and tick **Hide the real wheel from games**.
5. Start your game after the wheel is hidden. A game that was already open still sees it.

The wheel is hidden only while WheelPad is open. It comes back when WheelPad closes, even after a crash, because WheelPad uses HidHide's list for the running program only. WheelPad and Pit House still see it. Other programs don't, including games that use the wheel directly.

If Pit House loses the wheel, untick the box, then restart Pit House.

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
| The game sees two controllers | Unplug other controllers and turn off Steam Input. If one of them is your wheel, [hide it](#hide-the-real-wheel). |
| Gas or a button stays pressed | Click **Start controller** again. This clears a leftover controller. |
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

See [CONTRIBUTING.md](CONTRIBUTING.md). Changes are in [CHANGELOG.md](CHANGELOG.md).

## License

WheelPad's own code is under the [MIT License](LICENSE). That license does not cover the parts below.

| Part | License | In this repository? |
|---|---|---|
| [HIDMaestro](https://github.com/hifihedgehog/HIDMaestro) 2.4.2 | MIT, see [its license](lib/HIDMaestro/LICENSE) and [notices](lib/HIDMaestro/THIRD-PARTY-NOTICES.txt) | Yes |
| [Vortice.DirectInput](https://github.com/amerkoleci/Vortice.Windows) 3.8.3 | MIT | No, NuGet downloads it |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) 12.2.1 | MIT. Its parts SkiaSharp and HarfBuzzSharp are MIT, and ANGLE has its own license | No, NuGet downloads it |
| [Moza SDK](https://mozaracing.com/pages/sdk) 1.0.1.8 | Belongs to Gudsen (Moza Racing). **No license found**, see [the notice](lib/MozaSDK/NOTICE.txt). It came with the [licenses of OpenSSL, libcoap and nanoCBOR](lib/MozaSDK/Licenses) | Yes |

WheelPad is not made or approved by Moza, Microsoft or any game company. All names belong to their owners.
