# Weeknd Album Themes — Integration Plan

**Status: theme files, fonts and backgrounds are BUILT and WIRED IN.
This file is now the record of what shipped, not a plan.**
The 12 album themes are live in the theme picker (categorized, 31 looks
total), the title renders in each album's own font, and the fonts are
bundled in `Themes/Weeknd/Fonts/`. Sections 1–5 below describe the wiring
as it stands (Nov 30, 2026); §6 is the font record; §8 is what Terry
still needs to verdict.

## What already exists (do not rebuild)

- 12 theme dictionaries in `Themes/Weeknd/` — one per Weeknd album
  (Dawn FM has two: standard + Collector's Edition), each with the same
  15 `Tj*` brushes and the same 11 implicit styles as
  `Themes/DarkOrange.xaml`, plus three album-only resources:
  - `TjTitleFont` — `FontFamily` for the title (top right)
  - `TjTitleFontWeight` — `FontWeight` for the title
  - `TjBackgroundImage` — `ImageBrush` for the era background
- 10 bundled fonts in `Themes/Weeknd/Fonts/` (see §6 for licensing)
- 12 backgrounds in `Themes/Weeknd/Images/` — original gradient/glow
  placeholders in each album's colours (see §7)

## 1. ThemeManager — load the album files

File: `Helpers/ThemeManager.cs`, method `FileNameForTheme(string theme)`.
One case per album (the pack URI is built as
`"pack://application:,,,/Themes/" + FileNameForTheme(theme)`, so the
`Weeknd/` prefix is all that is needed):

```csharp
case "House of Balloons":
    return "Weeknd/HouseOfBalloons.xaml";
case "Thursday":
    return "Weeknd/Thursday.xaml";
case "Echoes of Silence":
    return "Weeknd/EchoesOfSilence.xaml";
case "Trilogy":
    return "Weeknd/Trilogy.xaml";
case "Kiss Land":
    return "Weeknd/KissLand.xaml";
case "Beauty Behind the Madness":
    return "Weeknd/BeautyBehindTheMadness.xaml";
case "Starboy":
    return "Weeknd/Starboy.xaml";
case "My Dear Melancholy,":
    return "Weeknd/MyDearMelancholy.xaml";
case "After Hours":
    return "Weeknd/AfterHours.xaml";
case "Dawn FM":
    return "Weeknd/DawnFM.xaml";
case "Dawn FM (Collector's)":
    return "Weeknd/DawnFMCollectors.xaml";
case "Hurry Up Tomorrow":
    return "Weeknd/HurryUpTomorrow.xaml";
```

No other ThemeManager change is needed: the existing remove-old-dictionary
logic recognises a theme by its `TjBackground` brush, and every album theme
defines it, so switching between presets, Custom and album themes works
with the same code path. A theme that fails to load still just leaves the
default WPF look — the editor never breaks over it.

## 2. Settings — put the albums in the theme picker

File: `Tabs/SettingsViewModel.cs`. The picker is categorized now
(presets, Weeknd albums, Vault Hunters, Manufacturers, Custom) via
`_ThemeCategories` — 31 looks total. The album names live in the
Weeknd category in album order, oldest first:

```csharp
"House of Balloons",
"Thursday",
"Echoes of Silence",
"Trilogy",
"Kiss Land",
"Beauty Behind the Madness",
"Starboy",
"My Dear Melancholy,",
"After Hours",
"Dawn FM",
"Dawn FM (Collector's)",
"Hurry Up Tomorrow",
```

The `Theme` setter validates against the category lists and calls
`ThemeManager.ApplyTheme(value)`, and the saved theme is validated the
same way on load — so once the names are in the list, picking an album
applies it live and it persists across reopen exactly like the presets.

## 3. Title — album font, top right

File: `ShellView.xaml`. The title TextBlock sits at the right end of the
toolbar row, bound to `TjTitleFont` / `TjTitleFontWeight` via
`DynamicResource`. The 5 presets and Custom do not define those keys,
so on a preset theme the title falls back to the default font — exactly
the old look. On an album theme it renders in that album's font.

**Title font per album (as shipped, Nov 30, 2026):**
House of Balloons / Thursday / Echoes of Silence / Trilogy —
`#Helvetica` Bold (bundled Helvetica-Bold.ttf) ·
Kiss Land — Alexander's QMM font (see below) ·
Beauty Behind the Madness — `#Mars Attacks` ·
Starboy — `#Frisans Std` Black (bundled frisans-std-black.otf) ·
My Dear Melancholy, — `#Engravers Bold` ·
After Hours — `#Abel Roman Aurora` (Aurora's recreation, see §6) ·
Dawn FM / Dawn FM (Collector's) — `#Klarissa` (bundled DawnFM.ttf) ·
Hurry Up Tomorrow — `#Impact` (bundled impact.ttf).

**Kiss Land is the exception:** `KissLand.xaml` still defines
`TjTitleFont` = Segoe UI (untouched). The QMM font is applied by a
`DataTrigger` on the theme name in `ShellView.xaml`'s title style
(`pack://application:,,,/Themes/Weeknd/Fonts/#Kiss Land (FONT) by QMM`,
FontWeight Normal — the QMM font is a single-weight face, so Bold would
only be synthesised). Terry's call (Nov 30, 15:14): use Alexander's
actual font for the Kiss Land title, "a good way to show off his work."

**Title sizes (Terry, Nov 30, 2026):** the album fonts draw thin and
narrow next to Echoes of Silence's fat Helvetica Bold, so the thin ones
get a bigger size AND synthesised Bold to match its visual presence, not
just its cap height. Base FontSize is 28 (as a Style setter — a local
FontSize="28" on the TextBlock beat every DataTrigger, so the round 2-3
bumps never showed on screen at all; fixed Nov 30 17:30). DataTriggers
in `ShellView.xaml`, round 3: Kiss Land 52 · Beauty Behind the Madness
84 + Bold (Mars Attacks draws tiny, ~0.43 ink/em) · My Dear Melancholy,
24 (32 still filled the whole corner, ~610px wide — Terry Nov 30 17:29:
"still too large") · After Hours 52 + Bold · Dawn FM 34 (left alone —
Terry says it looks great) · Dawn FM (Collector's) 34 (left alone).

## 4. Background image — the era backdrop

Each album theme defines `TjBackgroundImage` (an `ImageBrush`,
`Stretch="UniformToFill"`, pointing at `Images/<Album>Background.jpg`).
The shell needs one backdrop element behind the content. In
`ShellView.xaml`, wrap the outer `DockPanel` in a `Grid` and put a
`Border` first so it sits behind everything:

```xml
<Grid>
    <Border Background="{DynamicResource TjBackgroundImage}" />
    <DockPanel>
        <!-- existing shell content, unchanged -->
    </DockPanel>
</Grid>
```

On the 5 presets and Custom, `TjBackgroundImage` does not exist, so the
`Border` renders transparent and the solid `TjBackground` shows — no
change to the current look.

**Honest limitation — read before promising Terry a full-bleed photo:**
the tab views are opaque by design (each tab view sets its own solid
`TjBackground`, and the `TabControl` does too), so the backdrop Border
only shows through at transparent gaps and window edges. The colours and
the album-font title are the immediate visible win. For the image to show
across the whole window, the tab views' solid backgrounds would have to
be relaxed to transparent — that is a follow-up design decision (text over
a photo needs a dark scrim for readability), not part of this wiring.
Do not claim the full-window photo until that pass is done.

## 5. csproj — include the fonts and images as resources

The project is SDK-style, so the new `.xaml` theme files are globbed as
`Page` automatically — no csproj change for them. But this project lists
its images explicitly (`<Resource Include="Resources\..." />`), so the
fonts and backgrounds are listed explicitly too (same pattern, same
`ItemGroup` as the existing `Resources\` entries). All 10 fonts are
included:

```xml
<Resource Include="Themes\Weeknd\Fonts\KissLand-AuroraRecreation.ttf" />
<Resource Include="Themes\Weeknd\Fonts\Kiss Land (FONT) by QMM.ttf" />
<Resource Include="Themes\Weeknd\Fonts\AfterHoursFont.otf" />
<Resource Include="Themes\Weeknd\Fonts\DawnFM.ttf" />
<Resource Include="Themes\Weeknd\Fonts\Helvetica-Bold.ttf" />
<Resource Include="Themes\Weeknd\Fonts\frisans-std-black.otf" />
<Resource Include="Themes\Weeknd\Fonts\Engravers Bold Regular.ttf" />
<Resource Include="Themes\Weeknd\Fonts\impact.ttf" />
<Resource Include="Themes\Weeknd\Fonts\Mars Attacks.ttf" />
<Resource Include="Themes\Weeknd\Fonts\AbelRoman-AuroraRecreation.ttf" />
<Resource Include="Themes\Weeknd\Images\HouseOfBalloonsBackground.jpg" />
<Resource Include="Themes\Weeknd\Images\ThursdayBackground.jpg" />
<Resource Include="Themes\Weeknd\Images\EchoesOfSilenceBackground.jpg" />
<Resource Include="Themes\Weeknd\Images\TrilogyBackground.jpg" />
<Resource Include="Themes\Weeknd\Images\KissLandBackground.jpg" />
<Resource Include="Themes\Weeknd\Images\BeautyBehindTheMadnessBackground.jpg" />
<Resource Include="Themes\Weeknd\Images\StarboyBackground.jpg" />
<Resource Include="Themes\Weeknd\Images\MyDearMelancholyBackground.jpg" />
<Resource Include="Themes\Weeknd\Images\AfterHoursBackground.jpg" />
<Resource Include="Themes\Weeknd\Images\DawnFMBackground.jpg" />
<Resource Include="Themes\Weeknd\Images\DawnFMCollectorsBackground.jpg" />
<Resource Include="Themes\Weeknd\Images\HurryUpTomorrowBackground.jpg" />
```

If the build ever reports a missing font/image resource, this is the first
place to look.

## 6. Fonts — what is bundled, what is used, what is NOT used

**Bundled AND used (in `Themes/Weeknd/Fonts/`, referenced by pack URI):**
- `Kiss Land (FONT) by QMM.ttf` — family **Kiss Land (FONT) by QMM**.
  Alexander's own font (his interpretation of the Kiss Land lettering,
  NOT the official cover font). Added Nov 30, 2026 on Terry's instruction
  ("use his actual font... a good way to show off his work") — this
  supersedes the earlier plan to use only Aurora's recreation. Used for
  the Kiss Land title via the `ShellView.xaml` DataTrigger. Credited on
  the Updates page: "The Kiss Land title font was made by QMM /
  Alexander." (No link: Alexander's Boosty page,
  boosty.to/quality_motion_music, is BANNED — checked Nov 30, 2026.
  Terry has not yet said whether to link his YouTube or Telegram
  instead.)
- `AbelRoman-AuroraRecreation.ttf` — family **Abel Roman Aurora**.
  Aurora's fully-original recreation of the After Hours cover lettering.
  Used for the After Hours title. This is NOT the real Abel Roman font —
  the real one is a custom font, not downloadable anywhere, which is why
  the recreation exists. (The fan-made AFTERHOURS font was tried first
  and replaced on Terry's call: "you mean After Hours, the font that we
  created, right?" — Nov 30, 2026.)
- `Mars Attacks.ttf` — family **Mars Attacks**. Beauty Behind the
  Madness title font — Terry's correction (Nov 30): "BBTM has its own
  font, the Mars font." Confirmed by Terry from a rendered preview.
- `Helvetica-Bold.ttf` — family **Helvetica**, Bold. House of Balloons,
  Thursday, Echoes of Silence, Trilogy titles. Bundled from the fonts
  Terry supplied (Fonts.7z). Helvetica is commercial (Monotype) — it is
  in the repo because Terry gave us the file and asked for these titles
  to use it; if that ever becomes a problem, swap back to the
  system-name reference with an Arial fallback.
- `frisans-std-black.otf` — family **Frisans Std**, Black (the only
  Frisans face in the supplied fonts). Starboy title. Frisans is
  commercial — same note as Helvetica: bundled from Terry's supplied
  fonts.
- `Engravers Bold Regular.ttf` — family **Engravers Bold**. My Dear
  Melancholy title.
- `DawnFM.ttf` — family **Klarissa**. The Dawn FM logo font (the file is
  named "Dawn FM.ttf", its internal family name is Klarissa). Klarissa is
  freeware per its distributor (Typographer Mediengestaltung); licence not
  formally verified — swap it if Terry wants to be extra safe.
- `impact.ttf` — family **Impact**. Hurry Up Tomorrow title. Impact
  ships with Windows; bundling it is harmless.

**Bundled but NOT used (still in `Fonts/` + csproj, harmless):**
- `KissLand-AuroraRecreation.ttf` — family **Kiss Land Aurora**.
  Aurora's fully-original recreation of the Kiss Land lettering (v8, no
  QMM glyphs). Was the Kiss Land title font until Nov 30, 2026, when
  Terry told us to use Alexander's actual font instead. Free to share
  with XO Hub, per Terry.
- `AfterHoursFont.otf` — family **AFTERHOURS**. The fan-made After Hours
  logo font. Renamed from "After Hours Font.otf" (spaces break pack
  URIs). Was the After Hours title font until Nov 30, 2026, when Terry
  told us to use the Abel Roman recreation instead. Freely distributed
  fan font; licence not formally verified.

**Judgment calls Terry may still correct:** Thursday + Echoes of Silence
have no specific font in the research — Helvetica Bold was chosen for
trilogy-era consistency. Trilogy: research says only "bold sans-serif,
no specific font confirmed". Dawn FM (Collector's) uses the same
Klarissa as Dawn FM. Starboy weight Black (only Frisans face available).

**Referenced by system name, NOT bundled:** none anymore — Georgia is
no longer used by any theme (Thursday, Echoes of Silence, Beauty Behind
the Madness and My Dear Melancholy, all moved to bundled fonts Nov 30,
2026).

## 7. Backgrounds — placeholders Terry can swap

Every `Images/<Album>Background.jpg` is an original 1920×1080 gradient +
glow + grain + vignette in the album's colours, generated locally — no
album artwork, no photos of Abel, nothing copyrighted. That is deliberate:
bundling album covers or era photos in a public GitHub release would be
a licensing problem. (The 12 Weeknd photos that were briefly in the
themes were removed Nov 29, 2026; the JPGs still sit unreferenced in
`Themes/Weeknd/Images/`.)

To use a real era photo instead, replace the JPG with the photo (same
file name, same folder) — the theme picks it up with no code change.
Keep it dark-ish at the top (the title and toolbar live there) and
1920×1080 or larger.

## 8. What Terry should check when he tests

1. Pick each album theme in Settings — the whole editor re-skins to the
   album's colours, and the title (top right) renders in that album's
   font at the bigger sizes (base 28; Kiss Land 36; BBTM 56; MDM 36;
   After Hours 36; Dawn FM 34). Kiss Land should read in Alexander's
   QMM lettering; After Hours in the Abel Roman recreation; BBTM in
   Mars Attacks.
2. Switch back to a preset (e.g. Borderlands Orange) — the title falls
   back to the default font and nothing looks broken.
3. Reopen the editor with an album theme saved — it should restore,
   including the title font and the background.
4. Colours he may want to correct (my best judgment, he decides):
   the 13 new themes' colours (Vault Hunters + Manufacturers + the
   Weeknd set) are Aurora's judgment from the covers — Terry hasn't
   verdict'd them yet.
5. The background image: right now it only shows at the edges (see §4).
   If he wants the full-window photo, that is the follow-up pass.

## Files in this task

```
Themes/Weeknd/HouseOfBalloons.xaml
Themes/Weeknd/Thursday.xaml
Themes/Weeknd/EchoesOfSilence.xaml
Themes/Weeknd/Trilogy.xaml
Themes/Weeknd/KissLand.xaml
Themes/Weeknd/BeautyBehindTheMadness.xaml
Themes/Weeknd/Starboy.xaml
Themes/Weeknd/MyDearMelancholy.xaml
Themes/Weeknd/AfterHours.xaml
Themes/Weeknd/DawnFM.xaml
Themes/Weeknd/DawnFMCollectors.xaml
Themes/Weeknd/HurryUpTomorrow.xaml
Themes/Weeknd/INTEGRATION.md          (this file)
Themes/Weeknd/Fonts/KissLand-AuroraRecreation.ttf
Themes/Weeknd/Fonts/Kiss Land (FONT) by QMM.ttf
Themes/Weeknd/Fonts/AfterHoursFont.otf
Themes/Weeknd/Fonts/DawnFM.ttf
Themes/Weeknd/Fonts/Helvetica-Bold.ttf
Themes/Weeknd/Fonts/frisans-std-black.otf
Themes/Weeknd/Fonts/Engravers Bold Regular.ttf
Themes/Weeknd/Fonts/impact.ttf
Themes/Weeknd/Fonts/Mars Attacks.ttf
Themes/Weeknd/Fonts/AbelRoman-AuroraRecreation.ttf
Themes/Weeknd/Images/<Album>Background.jpg   (12 files)
```
