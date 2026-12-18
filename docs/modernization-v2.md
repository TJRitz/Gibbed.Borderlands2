# TJ Borderlands Save Editor — packaging and .NET 8 plan

Status at build 732 (Dec 18, 2026): theme styles are one shared
dictionary, save discovery is async, and TJ's SaveFormats plus
TJ.Borderlands.GameInfo multi-target `net48;net8.0`. The shipped
1.4.x editor stays .NET Framework 4.8 until Terry tests a v2 build.

## Packaging today

- `SaveEdit Packaging` configuration embeds referenced DLLs as
  resources (`AssembliesToEmbed` in the SaveEdit csproj) and
  `Startup.cs` resolves them through `AssemblyResolve`, producing
  one exe plus the legacy-name bridge copy.
- The updater swaps the exe in place; the Inno Setup installer and
  the zip carry the same exe. Release assets keep hyphenated names.

## 2.0.0 packaging target

1. Retarget SaveEdit to `net8.0-windows`, `UseWPF`, and publish
   single-file, framework-dependent first (smaller download, needs
   the .NET 8 Desktop Runtime), with self-contained as the fallback
   if runtime-missing reports appear.
2. Delete `AssembliesToEmbed` and the `AssemblyResolve` loader only
   after the single-file publish is proven on the Dell: launch,
   open-edit-save a test copy, updater swap from a 1.4.x install,
   installer install/uninstall, and zip run.
3. Keep the legacy exe-name bridge until Terry decides old-version
   users are done; the updater already accepts spaced, dotted, and
   hyphenated asset names.
4. Newtonsoft.Json is the only third-party package left. Evaluate
   System.Text.Json behind the existing TjJson entry point during
   the retarget; do not couple it to the first v2 build if the
   settings byte format would change.
5. TjContainer already replaced MEF/Caliburn composition, so no
   Microsoft DI migration is required; re-evaluate only if v2
   services outgrow explicit composition.

## Gates before tagging 2.0.0

- Build and Tests green on the retargeted solution.
- Dell proof on test copies only, screenshots of the real build.
- Terry's gameplay-feel test and explicit tag-now, as always.
- README, CHANGELOG, Updates tab, and release notes in sync in
  Terry's first-person voice.
