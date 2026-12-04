# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Build, folders, commit types, changelog and release steps: @CONTRIBUTING.md

## Commands

- There is no `.sln`. Always name a project in `dotnet` commands.
- Tests only: `dotnet test tests/WheelPad.Core.Tests --nologo`. One test: add `--filter "FullyQualifiedName~MapperTests"`. Test classes have no namespace.
- Tests cover `WheelPad.Core` only. The window, PadHost, pipe connection and Moza classes have none.
- `dist\WheelPad.exe --sim --shot <png>` saves a picture of the window and closes.
- `--sim` fakes only the wheel and motor. It uses the real profiles and settings in `%APPDATA%\WheelPad`, and Start controller (or `--start`) runs the real PadHost.

## Ask first

Ask the user before each run of PadHost, `--start`, the app without `--sim`, or anything in `spike/`. These can install a driver, ask for admin approval, or move the wheel. Reading, building and unit tests are fine.

## Style and workflow

- Commit directly to `main`. `ci:` is also used as a commit type.
- Short statements sharing one long line are deliberate. Match that style and never run `dotnet format` or add a formatter.
- Leave out `private`, name fields `_camelCase`, and use the one namespace `WheelPad` in every `src` project.
- Comments and user messages are short, plain English.
- The window uses code-behind, not MVVM. Rules that do not need the window go in plain classes in `WheelPad.Core`, with tests. Dialogs use `Ask` (native Win32 boxes) on purpose, because they wait for the answer.

## Safety rules

- Forces are off at every start. All forces together stay within `ForceController.MaxForce` (30%). Each force must end by itself if the app freezes.
- Use DirectInput for motor forces. The Moza SDK's force calls work only while our window is in front.
- Never change the wheel's turning limit through the Moza SDK. After that, the SDK reports the angle on the wrong scale.
- Use `HMBackend.Umdf2` only. Never use the usbip-win2 kernel driver.
- The host releases everything after 200 ms without a frame (`Host.StaleMs`). The guard kills a host that is silent for 500 ms (`Guard.HangMs`).
- Any line the host prints to stdout counts as a heartbeat. Print nothing else there. Use `Log`.
- Only one guard may run. A second one makes a second controller.

## Threads

- The engine has its own thread. Replace `Profile.Buttons` with a new dictionary, and `Profile.ComboKeys` and `Profile.Combos` with new lists, instead of changing them in place.
- Call `DirectInputForce` from one thread only. Forces run on the window's thread.
- `MozaSettings` calls can block. Never call them on the window's thread.

## Change together

- `PadButton` values: `Host.ToState` repeats the numbers by hand. The button lists are `ButtonSetup.Order`, `BuildButtons` in `MainWindow.axaml.cs`, and `Views.cs`. The `Look` and `Walk` values are above 16 bits, so they never go in `PadFrame.Buttons`. `Mapper` turns them into the right and left stick. While a `Walk` one is held, the wheel does not steer.
- A new `Profile` setting also needs `Sanitize`, a control in `MainWindow`, and `ProfileList.Copy`, which copies each setting by hand.
- Text the user sees: write English as `T($"...")` in C# or `{w:Tr '...'}` in XAML, and add it to `IndonesianTexts`. Tests find missing ones, but not text left outside `T`. Text that stays on screen also goes in `Text(() => ...)`, so it changes with the language.
- `PadFrame`: keep `Size`, `Write` and `Read` in step. `spike/FailsafeTest` compiles this file directly.
- Tab order in `MainWindow.axaml` and the `Tabs.SelectedIndex` switch in `MainWindow.axaml.cs`.
- Color keys in `App.axaml`: both Light and Dark.
- The log text `READY` and `GUARD pid= host=`: scripts in `spike/` read it.
- `HIDMaestro.Core.dll`: its SHA-256 is fixed in `spike/failsafe-elevated.ps1` and `spike/run-elevated.ps1`.
- Package versions are repeated in `README.md`. Safety text is repeated in `README.md`, `installer/notice.rtf` and `.github/scripts/release-notes.ps1`.

## Do not hand-edit

- `lib/`: third-party files.
- Keep the `ExcludeAssets` line for `Avalonia.BuildServices`. It blocks usage tracking on purpose.
