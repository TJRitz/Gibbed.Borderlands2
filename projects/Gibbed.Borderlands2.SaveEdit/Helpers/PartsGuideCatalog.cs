// Parts Guide catalog (TJ Ritz's fork, 2026-12-06).
// Loads the embedded parts-catalog.json generated from the
// editor's own game data (GearStats effects for BL2/TPS, BL1
// part props): every part with its slot, display name,
// manufacturer, plain-words effect lines and thumbnail key.
// No community-guide content is used.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal sealed class PartsGuideEffect
    {
        // Properties, not fields: WPF bindings do not resolve
        // public fields, which left names, effects and paints
        // blank in build #643.
        public string Text { get; set; }
        public bool Good { get; set; }
        public string Note { get; set; }
    }

    internal sealed class PartsGuideVariant : System.ComponentModel.INotifyPropertyChanged
    {
        public string Manufacturer { get; set; }
        public string Thumb { get; set; }

        private bool _IsSelected;
        public bool IsSelected
        {
            get { return this._IsSelected; }
            set
            {
                if (this._IsSelected != value)
                {
                    this._IsSelected = value;
                    var handler = this.PropertyChanged;
                    if (handler != null)
                    {
                        handler(this, new System.ComponentModel.PropertyChangedEventArgs("IsSelected"));
                    }
                }
            }
        }

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
    }

    internal sealed class PartsGuideEntry
    {
        public string Game { get; set; }
        public string Kind { get; set; }
        public string Path { get; set; }
        public string Slot { get; set; }
        public string Name { get; set; }
        public string Manufacturer { get; set; }
        public string Summary { get; set; }
        public string Thumb { get; set; }
        public List<PartsGuideEffect> Effects { get; set; } = new List<PartsGuideEffect>();
        // Manufacturer paints this part can legally wear, standard
        // paint first. Empty when the part has no render.
        public List<PartsGuideVariant> Variants { get; set; } = new List<PartsGuideVariant>();

        public string ManufacturerLine
        {
            get { return string.IsNullOrEmpty(this.Manufacturer) == true ? "Any manufacturer" : this.Manufacturer; }
        }
    }

    internal static class PartsGuideCatalog
    {
        private static bool _Loaded;
        private static string _LoadError;
        public static readonly List<PartsGuideEntry> Entries = new List<PartsGuideEntry>();

        public static string LoadError
        {
            get { EnsureLoaded(); return _LoadError; }
        }

        public static void EnsureLoaded()
        {
            if (_Loaded == true)
            {
                return;
            }
            _Loaded = true;
            try
            {
                var assembly = Assembly.GetAssembly(typeof(Gibbed.Borderlands2.GameInfo.InfoManager));
                using (var stream = assembly.GetManifestResourceStream(
                    "Gibbed.Borderlands2.GameInfo.Resources.parts-catalog.json"))
                {
                    if (stream == null)
                    {
                        _LoadError = "The parts catalog is missing from this build.";
                        return;
                    }
                    string text;
                    using (var reader = new StreamReader(stream))
                    {
                        text = reader.ReadToEnd();
                    }
                    var root = JsonParser.Parse(text) as JsonObject;
                    if (root == null)
                    {
                        _LoadError = "The parts catalog did not parse.";
                        return;
                    }
                    JsonValue partsValue;
                    if (root.TryGetValue("parts", out partsValue) == false ||
                        (partsValue as JsonArray) == null)
                    {
                        _LoadError = "The parts catalog is empty.";
                        return;
                    }
                    var parts = (JsonArray)partsValue;
                    foreach (var node in parts.Items)
                    {
                        var obj = node as JsonObject;
                        if (obj == null)
                        {
                            continue;
                        }
                        var entry = new PartsGuideEntry
                        {
                            Game = GetString(obj, "game"),
                            Kind = GetString(obj, "kind"),
                            Path = GetString(obj, "path"),
                            Slot = GetString(obj, "slot"),
                            Name = GetString(obj, "name"),
                            Manufacturer = GetString(obj, "manufacturer"),
                            Summary = GetString(obj, "summary"),
                            Thumb = GetString(obj, "thumb"),
                        };
                        JsonValue effectsValue;
                        var effects = obj.TryGetValue("effects", out effectsValue) == true
                            ? effectsValue as JsonArray
                            : null;
                        if (effects != null)
                        {
                            foreach (var enode in effects.Items)
                            {
                                var eobj = enode as JsonObject;
                                if (eobj == null)
                                {
                                    continue;
                                }
                                entry.Effects.Add(new PartsGuideEffect
                                {
                                    Text = GetString(eobj, "text"),
                                    Good = GetBool(eobj, "good"),
                                    Note = GetString(eobj, "note"),
                                });
                            }
                        }
                        JsonValue variantsValue;
                        var variants = obj.TryGetValue("variants", out variantsValue) == true
                            ? variantsValue as JsonArray
                            : null;
                        if (variants != null)
                        {
                            foreach (var vnode in variants.Items)
                            {
                                var vobj = vnode as JsonObject;
                                if (vobj == null)
                                {
                                    continue;
                                }
                                entry.Variants.Add(new PartsGuideVariant
                                {
                                    Manufacturer = GetString(vobj, "manufacturer"),
                                    Thumb = GetString(vobj, "thumb"),
                                });
                            }
                        }
                        Entries.Add(entry);
                    }
                }
            }
            catch (Exception ex)
            {
                _LoadError = "The parts catalog failed to load: " + ex.Message;
            }
        }

        private static string GetString(JsonObject obj, string key)
        {
            JsonValue value;
            if (obj.TryGetValue(key, out value) == false)
            {
                return null;
            }
            var str = value as JsonString;
            return str == null ? null : str.Value;
        }

        private static bool GetBool(JsonObject obj, string key)
        {
            JsonValue value;
            if (obj.TryGetValue(key, out value) == false)
            {
                return false;
            }
            var boolean = value as JsonBool;
            return boolean != null && boolean.Value;
        }

        public static List<string> SlotsFor(string game, string kind)
        {
            EnsureLoaded();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var slots = new List<string>();
            foreach (var entry in Entries)
            {
                if (entry.Game != game || entry.Kind != kind)
                {
                    continue;
                }
                if (seen.Add(entry.Slot) == true)
                {
                    slots.Add(entry.Slot);
                }
            }
            slots.Sort(SlotOrderCompare);
            return slots;
        }

        private static int SlotOrderCompare(string a, string b)
        {
            return SlotOrder(a).CompareTo(SlotOrder(b));
        }

        private static int SlotOrder(string slot)
        {
            switch (slot)
            {
                case "Body": return 0;
                case "Grip": return 1;
                case "Barrel": return 2;
                case "Sight": return 3;
                case "Stock": return 4;
                case "Elemental": return 5;
                case "Accessory1": return 6;
                case "Accessory2": return 7;
                case "Material": return 8;
                case "Alpha": return 10;
                case "Beta": return 11;
                case "Gamma": return 12;
                case "Delta": return 13;
                case "Epsilon": return 14;
                case "Zeta": return 15;
                case "Eta": return 16;
                case "Theta": return 17;
                default: return 50;
            }
        }

        public static string SlotLabel(string slot)
        {
            switch (slot)
            {
                case "Accessory1": return "Accessory #1";
                case "Accessory2": return "Accessory #2";
                case "LeftSide": return "Left Side";
                case "RightSide": return "Right Side";
                default: return slot;
            }
        }
    }
}
