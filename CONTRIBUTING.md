# Contributing to WheelPad

## Build

You need the .NET 10 SDK and PowerShell 7. The Moza files are in `lib/MozaSDK`.

```powershell
pwsh build.ps1                      # tests and builds into dist
pwsh installer\build-installer.ps1  # builds the setup file into installer\out
dist\WheelPad.exe --sim             # runs with a pretend wheel
```

## Folders

| Folder | What it has |
|---|---|
| `src/WheelPad.Core` | Mapping, profiles and force limits |
| `src/WheelPad.Moza` | Wheel reading and motor control |
| `src/WheelPad.PadHost` | Fake controller and its watcher. Runs as administrator |
| `src/WheelPad.App` | The window, made with Avalonia |
| `tests` | Automatic tests |
| `spike` | Small test programs |

To see how they work together, read [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Commit messages

Start each message with its type, like `fix: keep the profile after a rename`.

| Type | Use it for |
|---|---|
| `feat:` | Something new for the user |
| `fix:` | A bug fix |
| `docs:` | README and other text |
| `refactor:` | Code changes that should not change what the app does |
| `test:` | Automatic tests |
| `build:` | Building, the setup file and included libraries |
| `chore:` | Anything else |

Add `!` for a change that breaks something for users, like `feat!: use a new profile format`.

## Changelog

Add changes that users notice to **Unreleased** in [CHANGELOG.md](CHANGELOG.md).

## Checks

GitHub runs the tests and builds the setup file for every pull request and every push to `main`.

## Make a release

1. Change the version in `Directory.Build.props`. In `CHANGELOG.md`, put the changes under a heading like `## [0.2.0] - 2026-12-31` and leave **Unreleased** empty. Update the links at the bottom: **Unreleased** compares from the new tag, like `.../compare/v0.2.0...HEAD`, and the new version links to `.../releases/tag/v0.2.0`. Commit both to `main`.
2. Create a tag with the same version and push it:

```powershell
git tag v0.2.0
git push origin v0.2.0
```

GitHub then builds the setup file and publishes the release. Its notes are the text under that version in `CHANGELOG.md`. Without that text, nothing is published. The tag must look like `v0.2.0` and be on a commit in `main`. The tag decides the version of the setup file.
