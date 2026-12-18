using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

// Static XAML layout linter: catches the visual bug classes Terry kept finding
// by screenshot (clipped/uneven buttons, flip-flopping columns, grid overlaps,
// toolbar wrap) before a build ships. WPF cannot render on this Linux VM, so
// these rules encode the layout math instead.
public static class LayoutLint
{
    static readonly XNamespace P = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    public static List<string> Lint(string xaml, string fileName)
    {
        var problems = new List<string>();
        XDocument doc;
        try { doc = XDocument.Parse(xaml); }
        catch (Exception ex) { problems.Add(fileName + ": XML parse failed: " + ex.Message); return problems; }

        var all = doc.Descendants().ToList();

        // Rule B: no button/dropdown/combo exact height below the template-safe
        // minimum (28px clipped the TjDropDownButton template on Dec 4).
        foreach (var el in all.Where(e => e.Name.LocalName == "TjDropDownButton" || e.Name.LocalName == "Button" || e.Name.LocalName == "ComboBox"))
        {
            var h = (string)el.Attribute("Height");
            double hv;
            if (h != null && double.TryParse(h, out hv) && hv < 32)
                problems.Add(fileName + ": " + el.Name.LocalName + " Height=" + h + " is below the 32px template-safe minimum (clips text)");
        }

        // Rule A: toolbar WrapPanels must have uniform control heights.
        foreach (var panel in all.Where(e => e.Name.LocalName == "WrapPanel"))
        {
            var heights = panel.Elements()
                .Where(e => e.Name.LocalName == "TjDropDownButton" || e.Name.LocalName == "Button" || e.Name.LocalName == "ComboBox")
                .Select(e => (string)e.Attribute("Height"))
                .Where(h => h != null)
                .Distinct().ToList();
            if (heights.Count > 1)
                problems.Add(fileName + ": WrapPanel toolbar mixes heights (" + string.Join(", ", heights) + ") — controls must be even");
        }

        // Rule C: data-row templates (stat cards) must use fixed label+value
        // columns; an Auto value column makes the detail column flip-flop.
        foreach (var grid in all.Where(e => e.Name.LocalName == "Grid"))
        {
            var defs = grid.Elements(P + "Grid.ColumnDefinitions").FirstOrDefault();
            if (defs == null) continue;
            var widths = defs.Elements(P + "ColumnDefinition").Select(c => (string)c.Attribute("Width") ?? "*").ToList();
            bool hasStatBindings = grid.Elements().Any(d =>
            {
                var t = (string)d.Attribute("Text");
                return t != null && t.Contains("Path=Label");
            });
            if (hasStatBindings && widths.Count >= 3 && widths[1] == "Auto")
                problems.Add(fileName + ": stat-card value column is Auto — detail column will flip-flop; use a fixed width");
        }

        // Rule D: children of a multi-row Grid must declare Grid.Row, or they
        // pile onto row 0 and overlap (the Dec 4 Hybrid stat-card bug).
        foreach (var grid in all.Where(e => e.Name.LocalName == "Grid"))
        {
            var rows = grid.Elements(P + "Grid.RowDefinitions").FirstOrDefault();
            if (rows == null) continue;
            if (rows.Elements(P + "RowDefinition").Count() <= 1) continue;
            foreach (var child in grid.Elements())
            {
                if (child.Name.LocalName.Contains(".")) continue; // property elements (Grid.*, Message.Attach)
                if (child.Name.LocalName == "TjPropertyProxy") continue; // non-visual binding proxy, never rendered
                if (child.Attribute("Grid.Row") == null && child.Attribute("Grid.RowSpan") == null)
                    problems.Add(fileName + ": <" + child.Name.LocalName + "> inside a multi-row Grid has no Grid.Row — it will overlap row 0");
            }
        }

        // Rule E: one-row toolbar width simulation. Char width calibrated from
        // Terry's screenshots (FontSize 12, ~8.7px/char incl. spacing).
        // Since 1.3.0 the bar lives in InventorySectionView (the unified
        // eight-button bar) at full window width; the panel views carry
        // no toolbar of their own.
        const double charW = 9.0, pad = 12, arrow = 18, margin = 4;
        double panelW = (fileName.Contains("Backpack") || fileName.Contains("Bank")) ? 930 : 1860;
        foreach (var panel in all.Where(e => e.Name.LocalName == "WrapPanel"))
        {
            var controls = panel.Elements()
                .Where(e => e.Name.LocalName == "TjDropDownButton" || e.Name.LocalName == "Button" || e.Name.LocalName == "ToggleButton")
                .ToList();
            if (controls.Count < 4) continue;
            double total = 0;
            foreach (var c in controls)
            {
                string text = "";
                var tb = c.Descendants().FirstOrDefault(d => d.Name.LocalName == "TextBlock");
                if (tb != null) text = (string)tb.Attribute("Text") ?? "";
                if (text.Length == 0) text = (string)c.Attribute("Content") ?? "";
                double w = text.Length * charW + pad + (c.Name.LocalName == "TjDropDownButton" ? arrow : 0);
                // One-layout rhythm (Terry, Dec 5 2026): dropdown
                // buttons 150, plain toolbar buttons MinWidth 110.
                if (c.Name.LocalName == "TjDropDownButton" && w < 150) w = 150;
                if ((c.Name.LocalName == "Button" || c.Name.LocalName == "ToggleButton") && w < 110) w = 110;
                total += w + margin;
            }
            if (total > panelW)
                problems.Add(fileName + ": toolbar estimated width " + (int)total + "px exceeds panel " + (int)panelW + "px — last button will wrap");
        }

        // Rule I: part display text must not carry a RelativeSource
        // width binding — that binding silently never applied to
        // the selection box (Dec 4 2026 field failure). The clamp
        // lives in TjComboBox code (ContentSite MaxWidth); the
        // template text only wraps.
        foreach (var text in all.Where(e => e.Name.LocalName == "TextBlock"))
        {
            string width = (string)text.Attribute("Width");
            if (width != null && width.Contains("AncestorType"))
                problems.Add(fileName + ": part text uses an ancestor width binding — use the TjComboBox clamp instead");
        }

        // Rule K: list row templates must give the name a bounded
        // column. A horizontal StackPanel measures children with
        // infinite width, so wrapping text never wraps (Dec 4 2026:
        // gear names clipped at the panel edge).
        foreach (var template in all.Where(e => e.Name.LocalName == "ListView.ItemTemplate"))
        {
            bool badStack = template.Descendants().Any(e =>
                e.Name.LocalName == "StackPanel" &&
                (string)e.Attribute("Orientation") == "Horizontal");
            if (badStack)
                problems.Add(fileName + ": list row uses a horizontal StackPanel — name text will clip instead of wrapping");
            bool starColumn = template.Descendants().Any(e =>
                e.Name.LocalName == "ColumnDefinition" && (string)e.Attribute("Width") == "*");
            if (starColumn == false)
                problems.Add(fileName + ": list row has no star column for the name text");
        }

        // Rule L: RelativeSource ancestor bindings must name a type
        // that actually exists in the file (a ListBox binding inside
        // a ListView silently never resolves).
        var elementNames = new HashSet<string>(all.Select(e => e.Name.LocalName));
        foreach (var el in all)
        {
            foreach (var attr in el.Attributes())
            {
                string v = attr.Value;
                int idx = v.IndexOf("AncestorType={x:Type ", StringComparison.Ordinal);
                if (idx < 0) continue;
                string typeName = v.Substring(idx + 21).Split('}', ' ', ',')[0];
                // ListBoxItem is container-generated by ListBox (like
                // MenuItem by Menu), so it never appears literally in
                // XAML yet ancestor bindings to it resolve at runtime
                // (fix8: SDK row selection triggers).
                if (elementNames.Contains(typeName) == false && typeName != "ComboBox" && typeName != "Grid" && typeName != "Window" && typeName != "UserControl" && typeName != "ItemsControl" && typeName != "MenuItem" && typeName != "ListView" && typeName != "ListBoxItem")
                    problems.Add(fileName + ": AncestorType " + typeName + " never appears in this file — binding will not resolve");
            }
        }

        // Rule H: part display text must wrap, never cut off
        // (Terry, Dec 4 2026: effects text truncated in the combos).
        foreach (var tb in all.Where(e => e.Name.LocalName == "TextBlock"))
        {
            var t = (string)tb.Attribute("Text") ?? "";
            if ((t.Contains("PartDisplayNameWithDlcConverter") || t.Contains("PartDisplayNameConverter")) &&
                ((string)tb.Attribute("TextWrapping")) != "Wrap")
                problems.Add(fileName + ": part display TextBlock does not wrap — long effect text will cut off");
        }

        // Rule G: button text must be TextBlock, never Label — Label's
        // own template renders text differently and made New Weapon /
        // New Item look like leftovers from the old UI (Dec 4 2026).
        foreach (var btn in all.Where(e => e.Name.LocalName == "Button" || e.Name.LocalName == "TjDropDownButton"))
        {
            if (btn.Descendants().Any(d => d.Name.LocalName == "Label"))
                problems.Add(fileName + ": <" + btn.Name.LocalName + "> contains a Label — use TextBlock so every button renders the same");
        }

        // Rule N: one UI voice — no lowercase literal control text
        // (Rick-era strings), no local button templates, no local
        // button faces, no inherited combo box (Terry, Dec 5 2026).
        foreach (var el in all)
        {
            foreach (var attrName in new[] { "Content", "Text", "Header" })
            {
                var v = (string)el.Attribute(attrName);
                if (v != null && v.Length > 0 && char.IsLower(v[0]) &&
                    (el.Name.LocalName == "Button" || el.Name.LocalName == "TjDropDownButton" ||
                     el.Name.LocalName == "CheckBox" || el.Name.LocalName == "TextBlock" ||
                     el.Name.LocalName == "Label" || el.Name.LocalName == "MenuItem"))
                    problems.Add(fileName + ": " + el.Name.LocalName + " " + attrName + " starts lowercase (\"" + v.Substring(0, Math.Min(30, v.Length)) + "\") — Title Case is the UI voice");
            }
            if (el.Name.LocalName == "MyComboBox" || el.Name.LocalName == "PropertyProxy")
                problems.Add(fileName + ": inherited Gearbox control still in use — TJ helpers replace it");
        }
        foreach (var style in all.Where(e => e.Name.LocalName == "Style"))
        {
            var tt = (string)style.Attribute("TargetType") ?? "";
            if (tt.Contains("Button") == false) continue;
            foreach (var setter in style.Elements(P + "Setter"))
            {
                var prop = (string)setter.Attribute("Property");
                if (prop == "Template")
                    problems.Add(fileName + ": local Button style carries its own Template — the theme owns button templates");
                if (prop == "Background")
                {
                    var val = (string)setter.Attribute("Value") ?? "";
                    if (val.Contains("TjControlBackground") == false)
                        problems.Add(fileName + ": local Button style Background is " + val + " — the one face is TjControlBackground");
                }
            }
        }

        return problems;
    }

    // Rule M: theme unity — every theme's Button, ToggleButton,
    // TjDropDownButton, and ComboBox share one face (TjControlBackground,
    // MinHeight 32, radius 6, same chevron, same states), and the
    // TjDropDownButton template keeps its template parts (Terry, Dec 5 2026).
    public static List<string> LintTheme(string xaml, string fileName)
    {
        var problems = new List<string>();
        foreach (var target in new[] { "Button", "ToggleButton", "TjDropDownButton", "ComboBox" })
        {
            var block = ExtractStyleBlock(xaml, target);
            if (block == null)
            {
                problems.Add(fileName + ": no " + target + " style found");
                continue;
            }
            if (block.Contains("TjControlBackground") == false)
                problems.Add(fileName + ": " + target + " face is not TjControlBackground");
            if (block.Contains("TjButtonBackground"))
                problems.Add(fileName + ": " + target + " still uses the old TjButtonBackground face");
            if (Regex.IsMatch(block, "Property=\"MinHeight\"\\s*\\n?\\s*Value=\"32\"") == false)
                problems.Add(fileName + ": " + target + " MinHeight is not 32");
            if (block.Contains("CornerRadius=\"6\"") == false)
                problems.Add(fileName + ": " + target + " template lacks the shared 6px radius");
        }
        var dd = ExtractStyleBlock(xaml, "TjDropDownButton");
        if (dd != null)
        {
            if (Regex.IsMatch(dd, "Property=\"Height\""))
                problems.Add(fileName + ": TjDropDownButton style sets Height — panels own height (the 40px setter clipped bottoms)");
            if (dd.Contains("PART_Popup") == false || dd.Contains("PART_TjDropDownButton") == false)
                problems.Add(fileName + ": TjDropDownButton template lost a template part (PART_Popup/PART_TjDropDownButton)");
            if (dd.Contains("Data=\"M 0 0 L 4 4 L 8 0\"") == false)
                problems.Add(fileName + ": TjDropDownButton chevron differs from the combo chevron");
        }
        var tb = ExtractStyleBlock(xaml, "TextBox");
        if (tb != null && tb.Contains("CornerRadius=\"4\""))
            problems.Add(fileName + ": TextBox radius is 4 — inputs share the 6px radius");
        // Rule M additions (2026-12-05, 1.3.0): dropdowns close on
        // outside click, and data grids wear the theme.
        if (dd != null && dd.Contains("StaysOpen=\"False\"") == false)
            problems.Add(fileName + ": TjDropDownButton PART_Popup does not close on outside click (StaysOpen=\"False\" missing)");
        var dg = ExtractStyleBlock(xaml, "DataGrid");
        if (dg == null)
            problems.Add(fileName + ": no DataGrid style — grids show stock white (the BL1 grid bug)");
        else if (dg.Contains("TjSurface") == false && dg.Contains("TjBackground") == false)
            problems.Add(fileName + ": DataGrid face is not themed (TjSurface/TjBackground missing)");
        return problems;
    }

    static string ExtractStyleBlock(string xaml, string target)
    {
        var marker = "<Style TargetType=\"{x:Type " + (target == "TjDropDownButton" ? "local:TjDropDownButton" : target) + "}\"";
        int i = xaml.IndexOf(marker, StringComparison.Ordinal);
        if (i < 0) return null;
        int j = xaml.IndexOf("</Style>", i, StringComparison.Ordinal);
        if (j < 0) return null;
        return xaml.Substring(i, j - i);
    }
}
