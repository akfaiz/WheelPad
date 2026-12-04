# How WheelPad works

WheelPad reads a Moza wheel and shows it to games as an Xbox 360 controller. It can also move the wheel's motor.

To build it, see [CONTRIBUTING.md](../CONTRIBUTING.md).

## The big picture

```mermaid
flowchart LR
    wheel[Moza wheel]
    game[Game]
    subgraph app["WheelPad.exe (normal user)"]
        engine[Engine and Mapper]
        forces[ForceController]
    end
    subgraph admin["WheelPad.PadHost.exe (administrator)"]
        guard[guard]
        host[host]
    end
    driver[HIDMaestro fake controller]

    wheel -- "angle, pedals, buttons" --> engine
    engine -- "controller state" --> host
    host --> driver --> game
    game -- vibration --> driver --> host
    host -- vibration --> forces
    forces -- "motor forces" --> wheel
    guard -. "starts and watches" .-> host
```

There are two programs because making a fake controller needs administrator rights. The window runs as the normal user.

## Projects

| Project | What it does | Uses |
|---|---|---|
| `WheelPad.Core` | The rules: mapping, profiles, force limits, turning limit, controller start and stop | Nothing else here |
| `WheelPad.Moza` | Reads the wheel, moves the motor, changes the turning limit | Core, Moza SDK, DirectInput |
| `WheelPad.PadHost` | Makes the fake controller and watches it | Core, HIDMaestro |
| `WheelPad.App` | The window | Core, Moza, Avalonia |

Core has no window, wheel or driver code, so tests can run without hardware. Other parts plug into it through interfaces:

| Interface | Real one | Pretend one (`--sim`) |
|---|---|---|
| `IWheelInput` | `MozaWheelInput` | `SimWheel` |
| `IWheelForce` | `DirectInputForce` | `NoForce` |
| `IWheelLimit` | `MozaSettings` | `SimLimit` |
| `IPadLink` | `PadClient` | None. `--sim` uses the real one |

The window uses code-behind. There are no view models. Rules that don't need the window are in Core:

| Class | What it does |
|---|---|
| `ProfileList` | Saves, copies and deletes profiles, and knows which are not saved |
| `ButtonSetup` | The steps for setting buttons |
| `MotorCheck` | Warns about the wheel's own motor settings |
| `PadSession` | Starts, stops and reconnects the controller |
| `Lang` | Finds each text in the chosen language. `IndonesianTexts` has the Indonesian ones |

## From the wheel to the game

1. `Engine` reads the wheel, then waits 5 ms, and repeats.
2. `Mapper` uses the profile to turn the reading into a `PadFrame`. A disconnected wheel gives an empty frame: everything released.
3. `PadClient` sends the frame to the host through a named pipe.
4. The host gives it to HIDMaestro, and the game sees an Xbox 360 controller.

While paused, the engine sends empty frames.

## From the game to the wheel

1. The game sets the controller's vibration, and HIDMaestro tells the host.
2. The next time the host gets a frame, it sends back any change in vibration.
3. `ForceController` adds the shaking to the center pull and smoothness, and keeps the total within its limit.
4. `DirectInputForce` sends the result to the motor.

DirectInput is used because the Moza SDK's force calls work only while the WheelPad window is in front.

## The pipe

The pipe is called `WheelPad.PadHost`. Only the same Windows user on the same PC may connect, one app at a time.

The app sends 13 bytes per frame. Numbers are little-endian.

| Byte | What it is |
|---|---|
| 0 | `1` = controller state, `0xFF` = stop and remove the controller |
| 1-2 | Buttons, one bit each |
| 3, 4 | Left trigger, right trigger |
| 5-12 | Left stick X and Y, then right stick X and Y, 2 bytes each |

The host sends back 2 bytes: left motor, right motor.

## Guard and host

`WheelPad.PadHost.exe` has three modes:

| Mode | What it does |
|---|---|
| `guard` | Starts the host and watches it. Only one may run |
| `host` | Has the fake controller. Only the guard starts it |
| `sweep` | Removes controllers left behind by dead programs. Keeps the driver |

- The host prints a line every 100 ms. **Any line counts as a sign of life**, so the host must print nothing else.
- The guard holds the host's input open. When it closes, the host knows the guard is gone and stops.

## When something fails

| What fails | What happens |
|---|---|
| The app stops sending | After 200 ms without a frame, the host releases every input. If only the window freezes, the engine keeps sending |
| The app crashes | The host releases every input at once. After 20 seconds without an app, it removes the controller and quits |
| The host crashes | The guard removes the controller and starts a new host, at most 3 times in 2 minutes. If the host was never ready, the guard gives up |
| The host freezes | After 500 ms of silence, the guard kills it, then does the same |
| The guard dies | The host releases every input and stops |
| The controller is gone | The app sends nothing and waits up to 20 seconds for it to come back |
| The wheel disconnects | Every input is released and forces turn off |
| The motor call fails | Forces turn off |

## Safety rules

- Forces are off at every start. They never come back by themselves.
- All forces together stay within 30% of what the motor accepts (`ForceController.MaxForce`).
- Forces grow slowly for 1 second after they are turned on.
- Each force is set to end 0.6 seconds after it was last sent, in case the app freezes. Don't rely on this: see [Stay safe](../README.md#stay-safe).
- The wheel's old turning limit is saved to a file before it changes. After a crash, the next start puts it back once the wheel is connected and near enough to the middle.
- A new turning limit is set only while the wheel is near the middle.
- If someone changed the limit in another program, such as Pit House, WheelPad keeps their value.
- Only HIDMaestro's user-mode driver (`Umdf2`) is used, never the usbip-win2 kernel driver.

## Threads in the app

| Thread | What runs there |
|---|---|
| Engine | Wheel reading, mapping and sending |
| Window | The window, vibration from the pipe, forces (every 50 ms), and switching profiles for games (every 2 seconds) |
| Background | The turning limit, the wheel's motor settings and the wheel model, because the wheel can be slow to answer |

- The engine reads the current profile at any time. Replace `Profile.Buttons` with a new dictionary, and `Profile.ComboKeys` and `Profile.Combos` with new lists. Never change them in place.
- Call `DirectInputForce` and `PadSession` from the window's thread only.
- Never call `LimitKeeper.Step` on the window's thread. It can block.

## Saved files

| Where | What |
|---|---|
| `%APPDATA%\WheelPad\profiles` | One JSON file per profile |
| `%APPDATA%\WheelPad\settings.json` | App settings: colors and language |
| `%LOCALAPPDATA%\WheelPad\wheel-limit.json` | The wheel's old turning limit. Only there while a limit needs to be put back |
| `%LOCALAPPDATA%\WheelPad\logs` | `guard.log` and `host.log` |

Profiles, settings and the turning limit are written to a temporary file first, then swapped in. A crash should not leave half a file.

## Tests

The tests cover Core only. The window, the pipe, PadHost and the Moza code need to be tried by hand. The small programs in `spike` help with that, but some of them install a driver or need a real wheel.
