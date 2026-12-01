# Release workflow

How a version goes out, the same way every time. This is the professional
routine: one changelog, one test pass, one tag, and the release builds
itself.

## The rule

`CHANGELOG.md` is the source of truth. The in-app Updates page, the release
notes, and the README all copy from it — never the other way around. When a
change lands, it goes under **Unreleased** in `CHANGELOG.md` first.

## Steps

1. **Push the change** with the GitHub connector (direct push to `master`).
   Every push starts a build automatically.
2. **Wait for the build to go green.** Check the repo's Actions list. A red
   build means fix it and push again — never ship a red build.
3. **Send Terry the exe in chat.** The build artifact is the bare exe
   (GitHub wraps the download in a zip). Never publish before he tests it.
4. **Terry tests it.** If he finds a bug, go back to step 1. If he says go,
   carry on.
5. **Bump the version** in `Helpers/AppInfo.cs` (`CurrentVersion`) when the
   release is a new version: 1.0.0, then 1.1, 1.2, and so on.
6. **Move the changelog lines** from **Unreleased** into the new version's
   section in `CHANGELOG.md`, with the release date.
7. **Update the in-app Updates page** (`Tabs/AboutView.xaml`, "What's new")
   to match `CHANGELOG.md`, and move shipped items out of "Coming next".
8. **Copy the version's notes into the release notes** in
   `.github/workflows/build.yml` (the `$notes` block) — same items as the
   changelog section, shorter words. This file can only go up through the
   browser (GitHub's API refuses to write workflow files), so upload it from
   the repo's Upload files page, never by pasting.
9. **Create the tag** (`v1.0`, `v1.1`, …). The workflow creates the release
   automatically: title is the version, and it attaches **both** the exe and
   a zip of the exe. The exe asset must keep its exact name
   (`TJ Ritzs Borderlands Save Editor.exe`, plus the legacy-named copy `TJ Ritzs Borderlands 2 Save Editor.exe` the build also produces) because the auto-updater
   downloads it by name.
10. **Check the release page** shows both assets and the right notes.
11. **Refresh `README.md`** from `CHANGELOG.md`, and keep in it: "extract
    the zip anywhere and run the exe", and the Windows Defender
    false-positive note (unsigned exe — click Allow).
12. **Announce it:** the Discord server, then r/BL2modding.
13. **Start the next Unreleased section** in `CHANGELOG.md` so the next
    change has somewhere to go.

## Things that stay true

- The repo stays public. Releases are free; donations are PayPal only.
- The auto-updater reads `releases/latest`, so "Could not check for
  updates" is expected until the first release exists.
- Gibbed's About is gone — the Updates tab replaces it. The README, the
  repo front page, and the release notes must say that.
- Never tag before Terry approves the test build.
