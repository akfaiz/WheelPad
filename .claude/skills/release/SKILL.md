---
name: release
description: Prepare and publish a WheelPad release. Checks the version, tests, changelog and hardware checks, then pushes the tag.
disable-model-invocation: true
---

Release version: $ARGUMENTS

If no version was given, ask for one. It must look like `0.2.0`. Stop at the first step that fails and say why.

1. **Check the repo.** You are on `main`, the working tree is clean, `origin` exists, and the tag `v<version>` does not exist locally or on `origin`. Run `git fetch origin` and check that `main` is not behind `origin/main`. If there is no `origin`, stop: publishing needs the GitHub remote.
2. **Set the version.** Change `<Version>` in `Directory.Build.props` to the release version. Nothing else checks that it matches the tag.
3. **Update the changelog.** In `CHANGELOG.md`, put the Unreleased changes under `## [<version>] - <today, YYYY-MM-DD>` and leave **Unreleased** empty.
4. **Check the release notes.** Run `pwsh .github/scripts/release-notes.ps1 -Version <version>` and show the result from `release-notes.md` (ignored by git).
5. **Build.** Run `pwsh installer\build-installer.ps1`. It runs the tests and makes `installer\out\WheelPad-Setup-<version>.msi`. Check that this file exists.
6. **Hardware checks.** The user does these on a real wheel with that MSI. Ask them to confirm all four. Do not go on until they have, and never mark one as done yourself.
   - Controller in a game: buttons, steering and pedals work as an Xbox 360 controller.
   - Forces and limits: vibration, the force cap and the turning limit behave correctly.
   - Safety stops: controls release and the fake controller goes away when the app or PadHost is killed.
   - MSI: it installs, upgrades and uninstalls cleanly.
7. **Commit.** Show the diff, then commit both files to `main`, for example `build: release <version>`.
8. **Ask again before publishing.** Say that pushing the tag publishes the release. After a clear yes:

   ```powershell
   git push origin main
   git tag v<version>
   git push origin v<version>
   ```

9. **Watch.** Use `gh run list --workflow release.yml` and `gh run watch` to report the result. Never move or delete a pushed tag without asking.
