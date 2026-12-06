// Borderlands 1 Character panel (BL1 phase 1): identity,
// level/XP, cash, skill points, pack sizes, head/colors,
// vehicle, ammo pools. Edits land in the Bl1SaveGame on save.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using Caliburn.Micro;
using Gibbed.Borderlands2.FileFormats.WillowOneSave;
using Gibbed.Borderlands2.GameInfo.Bl1;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(Bl1CharacterViewModel))]
    internal class Bl1CharacterViewModel : PropertyChangedBase
    {
        private string _CharacterName = string.Empty;
        private string _PlayerClass;
        private int _Level = 1;
        private int _Experience;
        private int _SkillPoints;
        private int _Cash;
        private bool _FinishedPlaythrough1;
        private int _BackpackSize = 12;
        private int _EquipSlots = 2;
        private int _Head;
        private int _Color1;
        private int _Color2;
        private int _Color3;
        private int _VehicleColor1;
        private int _VehicleColor2;
        private int _VehicleType1;
        private int _VehicleType2;
        private string _CurrentLocation = string.Empty;
        private string _EditionText = "No save open";
        private string _SaveIdentityText = string.Empty;

        public ObservableCollection<Bl1AmmoPoolRow> AmmoPools { get; } =
            new ObservableCollection<Bl1AmmoPoolRow>();

        public IEnumerable<KeyValuePair<string, string>> PlayerClasses
        {
            get { return Bl1Data.PlayerClasses; }
        }

        public string CharacterName
        {
            get { return this._CharacterName; }
            set { if (this._CharacterName != value) { this._CharacterName = value; this.NotifyOfPropertyChange(nameof(CharacterName)); } }
        }

        public string PlayerClass
        {
            get { return this._PlayerClass; }
            set { if (this._PlayerClass != value) { this._PlayerClass = value; this.NotifyOfPropertyChange(nameof(PlayerClass)); } }
        }

        public int Level
        {
            get { return this._Level; }
            set { if (this._Level != value) { this._Level = value; this.NotifyOfPropertyChange(nameof(Level)); } }
        }

        public int Experience
        {
            get { return this._Experience; }
            set { if (this._Experience != value) { this._Experience = value; this.NotifyOfPropertyChange(nameof(Experience)); } }
        }

        public int SkillPoints
        {
            get { return this._SkillPoints; }
            set { if (this._SkillPoints != value) { this._SkillPoints = value; this.NotifyOfPropertyChange(nameof(SkillPoints)); } }
        }

        public int Cash
        {
            get { return this._Cash; }
            set
            {
                // Clamp, never wrap: the save field is int32
                // (see Bl1Data.ClampCapacity).
                var clamped = Bl1Data.ClampCapacity(value, int.MaxValue);
                if (this._Cash != clamped)
                {
                    this._Cash = clamped;
                    this.NotifyOfPropertyChange(nameof(Cash));
                    this.NotifyOfPropertyChange(nameof(CashCautionText));
                }
            }
        }

        public string CashCautionText
        {
            get
            {
                return Bl1Data.CapacityNeedsCaution(this._Cash, Bl1Data.CashTestedMax) == true
                    ? "$9,999,999 is tested safe in game; larger amounts are untested."
                    : string.Empty;
            }
        }

        public bool FinishedPlaythrough1
        {
            get { return this._FinishedPlaythrough1; }
            set { if (this._FinishedPlaythrough1 != value) { this._FinishedPlaythrough1 = value; this.NotifyOfPropertyChange(nameof(FinishedPlaythrough1)); } }
        }

        public int BackpackSize
        {
            get { return this._BackpackSize; }
            set
            {
                // Clamp, never wrap: backpack 9,999,999,999
                // crashed the game (int32 overflow into a bad
                // allocation). 1000 is field-verified safe;
                // past it the caution shows but the value
                // still saves (see Bl1Data.BackpackHardMax —
                // the field ladder will set the true ceiling).
                var clamped = Bl1Data.ClampCapacity(value, Bl1Data.BackpackHardMax);
                if (this._BackpackSize != clamped)
                {
                    this._BackpackSize = clamped;
                    this.NotifyOfPropertyChange(nameof(BackpackSize));
                    this.NotifyOfPropertyChange(nameof(BackpackCautionText));
                }
            }
        }

        public string BackpackCautionText
        {
            get
            {
                return Bl1Data.CapacityNeedsCaution(this._BackpackSize, Bl1Data.BackpackTestedMax) == true
                    ? "1000 slots is tested safe in game; much larger values are untested and can crash the game."
                    : string.Empty;
            }
        }

        public int EquipSlots
        {
            get { return this._EquipSlots; }
            set
            {
                var clamped = Bl1Data.ClampCapacity(value, int.MaxValue);
                if (this._EquipSlots != clamped)
                {
                    this._EquipSlots = clamped;
                    this.NotifyOfPropertyChange(nameof(EquipSlots));
                }
            }
        }

        public int Head
        {
            get { return this._Head; }
            set { if (this._Head != value) { this._Head = value; this.NotifyOfPropertyChange(nameof(Head)); } }
        }

        public int Color1
        {
            get { return this._Color1; }
            set { if (this._Color1 != value) { this._Color1 = value; this.NotifyOfPropertyChange(nameof(Color1)); } }
        }

        public int Color2
        {
            get { return this._Color2; }
            set { if (this._Color2 != value) { this._Color2 = value; this.NotifyOfPropertyChange(nameof(Color2)); } }
        }

        public int Color3
        {
            get { return this._Color3; }
            set { if (this._Color3 != value) { this._Color3 = value; this.NotifyOfPropertyChange(nameof(Color3)); } }
        }

        public int VehicleColor1
        {
            get { return this._VehicleColor1; }
            set { if (this._VehicleColor1 != value) { this._VehicleColor1 = value; this.NotifyOfPropertyChange(nameof(VehicleColor1)); } }
        }

        public int VehicleColor2
        {
            get { return this._VehicleColor2; }
            set { if (this._VehicleColor2 != value) { this._VehicleColor2 = value; this.NotifyOfPropertyChange(nameof(VehicleColor2)); } }
        }

        public int VehicleType1
        {
            get { return this._VehicleType1; }
            set { if (this._VehicleType1 != value) { this._VehicleType1 = value; this.NotifyOfPropertyChange(nameof(VehicleType1)); } }
        }

        public int VehicleType2
        {
            get { return this._VehicleType2; }
            set { if (this._VehicleType2 != value) { this._VehicleType2 = value; this.NotifyOfPropertyChange(nameof(VehicleType2)); } }
        }

        public string CurrentLocation
        {
            get { return this._CurrentLocation; }
            set { if (this._CurrentLocation != value) { this._CurrentLocation = value; this.NotifyOfPropertyChange(nameof(CurrentLocation)); } }
        }

        public string EditionText
        {
            get { return this._EditionText; }
            private set { if (this._EditionText != value) { this._EditionText = value; this.NotifyOfPropertyChange(nameof(EditionText)); } }
        }

        public string SaveIdentityText
        {
            get { return this._SaveIdentityText; }
            private set { if (this._SaveIdentityText != value) { this._SaveIdentityText = value; this.NotifyOfPropertyChange(nameof(SaveIdentityText)); } }
        }

        public void ImportData(Bl1SaveGame save)
        {
            this.CharacterName = save.CharacterName ?? string.Empty;
            this.PlayerClass = save.PlayerClass;
            this.Level = save.Level;
            this.Experience = save.Experience;
            this.SkillPoints = save.SkillPoints;
            this.Cash = save.Cash;
            this.FinishedPlaythrough1 = save.FinishedPlaythrough1 != 0;
            this.BackpackSize = save.BackpackSize;
            this.EquipSlots = save.EquipSlots;
            this.Head = save.Head;
            this.Color1 = save.Colors[0];
            this.Color2 = save.Colors[1];
            this.Color3 = save.Colors[2];
            this.VehicleColor1 = save.Vehicle[0];
            this.VehicleColor2 = save.Vehicle[1];
            this.VehicleType1 = save.Vehicle[2];
            this.VehicleType2 = save.Vehicle[3];
            this.CurrentLocation = save.CurrentLocation ?? string.Empty;

            // Show all eight pools (Bl1Data.AmmoPools), not
            // just the ones this character has picked up ammo
            // for yet. Missing pools display 0 and only
            // become real save records if edited (see
            // ExportData), so an untouched save still writes
            // back byte-identical. Any non-canonical pool a
            // modded save carries is kept after the eight.
            //
            // One row per pool name, first record wins: a
            // save can carry duplicate records for one pool
            // (build #595 multiplied them — see ExportData),
            // and each duplicate used to become its own grid
            // row (Terry's screenshot: Revolver, Rocket,
            // Grenade repeating under the eight). Duplicate
            // records stay in the save untouched — the row
            // edits the first record only — so an untouched
            // save still writes back byte-identical.
            this.AmmoPools.Clear();
            var shown = new HashSet<Bl1AmmoPool>();
            var shownNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var definition in Bl1Data.AmmoPools)
            {
                Bl1AmmoPool existing = null;
                foreach (var pool in save.AmmoPools)
                {
                    if (string.Equals(pool.Pool, definition.Value, StringComparison.OrdinalIgnoreCase) == true)
                    {
                        existing = pool;
                        break;
                    }
                }

                if (existing != null)
                {
                    shown.Add(existing);
                    shownNames.Add(definition.Value);
                    this.AmmoPools.Add(new Bl1AmmoPoolRow(existing, true));
                }
                else
                {
                    this.AmmoPools.Add(new Bl1AmmoPoolRow(
                        new Bl1AmmoPool
                        {
                            Resource = definition.Key,
                            Pool = definition.Value,
                            Remaining = 0.0f,
                            SduLevel = 0,
                        },
                        false));
                }
            }

            foreach (var pool in save.AmmoPools)
            {
                if (shown.Contains(pool) == true)
                {
                    continue;
                }

                if (shownNames.Add(pool.Pool ?? string.Empty) == false)
                {
                    // A duplicate record for a pool already
                    // on the grid: no second row, and the
                    // record itself is left exactly as the
                    // save carries it.
                    continue;
                }

                this.AmmoPools.Add(new Bl1AmmoPoolRow(pool, true));
            }

            this.EditionText = save.IsEnhanced == true
                ? "GOTY Enhanced (revision " + save.Revision + ")"
                : "Original 2009 GOTY (revision " + save.Revision + ")";
            var hours = save.TotalPlayTime / 3600;
            var minutes = (save.TotalPlayTime % 3600) / 60;
            this.SaveIdentityText =
                "Save slot " + save.SaveNumber +
                " · playtime " + hours + "h " + minutes + "m" +
                " · last saved " + FormatSaveDate(save.LastPlayedDate) +
                " · " + Bl1Data.ClassDisplayName(save.PlayerClass);
        }

        public void ExportData(Bl1SaveGame save)
        {
            save.CharacterName = this.CharacterName ?? string.Empty;
            if (string.IsNullOrEmpty(this.PlayerClass) == false)
            {
                save.PlayerClass = this.PlayerClass;
            }

            save.Level = this.Level;
            save.Experience = this.Experience;
            save.SkillPoints = this.SkillPoints;
            save.Cash = this.Cash;
            save.FinishedPlaythrough1 = this.FinishedPlaythrough1 == true ? 1 : 0;
            save.BackpackSize = this.BackpackSize;
            save.EquipSlots = this.EquipSlots;
            save.Head = this.Head;
            save.Colors[0] = this.Color1;
            save.Colors[1] = this.Color2;
            save.Colors[2] = this.Color3;
            save.Vehicle[0] = this.VehicleColor1;
            save.Vehicle[1] = this.VehicleColor2;
            save.Vehicle[2] = this.VehicleType1;
            save.Vehicle[3] = this.VehicleType2;
            save.CurrentLocation = this.CurrentLocation ?? string.Empty;

            foreach (var row in this.AmmoPools)
            {
                row.ExportData();
                if (row.InSave == false && row.ShouldMaterialize == true &&
                    save.AmmoPools.Contains(row.PoolRecord) == false)
                {
                    // A pool the save did not carry, edited by
                    // the user: it becomes a real record now.
                    // Untouched missing pools stay out, so an
                    // unedited save round-trips byte-identical.
                    //
                    // Materializing must be idempotent: this
                    // export runs on every serialize, dirty
                    // checks included, so the row is marked
                    // in-save the moment its record lands.
                    // Without the mark, every export appended
                    // another copy of each edited missing pool
                    // — build #595 wrote Terry's save full of
                    // duplicate pool records.
                    save.AmmoPools.Add(row.PoolRecord);
                    row.MarkMaterialized();
                }
            }
        }

        public void ClearData()
        {
            this.CharacterName = string.Empty;
            this.PlayerClass = null;
            this.Level = 1;
            this.Experience = 0;
            this.SkillPoints = 0;
            this.Cash = 0;
            this.FinishedPlaythrough1 = false;
            this.BackpackSize = 12;
            this.EquipSlots = 2;
            this.Head = 0;
            this.Color1 = 0;
            this.Color2 = 0;
            this.Color3 = 0;
            this.VehicleColor1 = 0;
            this.VehicleColor2 = 0;
            this.VehicleType1 = 0;
            this.VehicleType2 = 0;
            this.CurrentLocation = string.Empty;
            this.AmmoPools.Clear();
            this.EditionText = "No save open";
            this.SaveIdentityText = string.Empty;
        }

        private static string FormatSaveDate(string raw)
        {
            if (raw != null && raw.Length == 14)
            {
                return raw.Substring(0, 4) + "-" + raw.Substring(4, 2) + "-" + raw.Substring(6, 2) +
                       " " + raw.Substring(8, 2) + ":" + raw.Substring(10, 2) + ":" + raw.Substring(12, 2);
            }

            return raw ?? string.Empty;
        }
    }

    internal class Bl1AmmoPoolRow : PropertyChangedBase
    {
        private readonly Bl1AmmoPool _Pool;
        private float _Remaining;
        private int _SduLevel;

        public Bl1AmmoPoolRow(Bl1AmmoPool pool, bool inSave)
        {
            this._Pool = pool;
            this.InSave = inSave;
            this._Remaining = pool.Remaining;
            this._SduLevel = pool.SduLevel;
        }

        // True when the save already carries this pool.
        // False for a canonical pool shown at 0 because the
        // character has not picked up that ammo yet.
        public bool InSave { get; private set; }

        // Called by ExportData the moment this row's record
        // is added to the save, so a later export (the
        // dirty check serializes too) never adds it twice.
        public void MarkMaterialized()
        {
            this.InSave = true;
        }

        public Bl1AmmoPool PoolRecord
        {
            get { return this._Pool; }
        }

        // A missing pool becomes a save record only when the
        // user gives it ammo or an SDU level; leaving it at
        // 0 keeps the save byte-identical.
        public bool ShouldMaterialize
        {
            get { return this._Remaining != 0.0f || this._SduLevel != 0; }
        }

        public string DisplayName
        {
            get
            {
                // The game's internal grenade pool name;
                // players just call them grenades.
                if (this._Pool.Pool != null &&
                    this._Pool.Pool.IndexOf("Grenade_Protean", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "Ammo Grenade Pool";
                }

                return Bl1Data.PrettifyPath(this._Pool.Pool);
            }
        }

        public string ResourcePath
        {
            get { return this._Pool.Resource; }
        }

        public float Remaining
        {
            get { return this._Remaining; }
            set
            {
                if (this._Remaining != value)
                {
                    this._Remaining = value;
                    this.NotifyOfPropertyChange(nameof(Remaining));
                    this.NotifyOfPropertyChange(nameof(RemainingText));
                    this.NotifyCapacity();
                }
            }
        }

        public int SduLevel
        {
            get { return this._SduLevel; }
            set
            {
                if (this._SduLevel != value)
                {
                    this._SduLevel = value;
                    this.NotifyOfPropertyChange(nameof(SduLevel));
                    this.NotifyOfPropertyChange(nameof(SduLevelText));
                    this.NotifyCapacity();
                }
            }
        }

        // How much this pool can hold at its SDU level
        // (Bl1Data.TryGetAmmoCapacity, from the game's own
        // pool definitions). "—" for a pool the game data
        // does not name; no capacity is invented for those.
        public string CapacityText
        {
            get
            {
                int capacity;
                int maxCapacity;
                return Bl1Data.TryGetAmmoCapacity(
                    this._Pool.Pool, this._SduLevel, out capacity, out maxCapacity) == true
                    ? GridNumberText.FormatCount(capacity)
                    : "—";
            }
        }

        // Plain-words clamp note, shown exactly when the
        // typed amount is past what the pool holds. The
        // game clamps Remaining to capacity on load
        // (Terry's field test: 9999 at SDU 0 showed 200);
        // the editor still writes the typed number — the
        // note explains, it never rewrites.
        public string CapacityNote
        {
            get
            {
                int capacity;
                int maxCapacity;
                if (Bl1Data.TryGetAmmoCapacity(
                    this._Pool.Pool, this._SduLevel, out capacity, out maxCapacity) == false)
                {
                    return string.Empty;
                }

                if (this._Remaining <= capacity)
                {
                    return string.Empty;
                }

                var needed = Bl1Data.AmmoSduLevelNeeded(this._Pool.Pool, this._Remaining);
                if (needed >= 0 && needed <= Bl1Data.AmmoSduMaxLevel)
                {
                    return "The game will clamp this to " + GridNumberText.FormatCount(capacity) +
                        ". Raise the SDU level to " + GridNumberText.FormatCount(needed) +
                        " to hold " + GridNumberText.FormatAmount(this._Remaining) + ".";
                }

                return "The game will clamp this to " + GridNumberText.FormatCount(capacity) +
                    ". " + this.ShortName + " holds at most " +
                    GridNumberText.FormatCount(maxCapacity) + ", at SDU level " +
                    GridNumberText.FormatCount(Bl1Data.AmmoSduMaxLevel) + ".";
            }
        }

        // "Ammo Repeater Pistol Pool" -> "Repeater Pistol"
        // for note sentences; DisplayName keeps the full
        // grid name.
        private string ShortName
        {
            get
            {
                var name = this.DisplayName ?? string.Empty;
                if (name.StartsWith("Ammo ", StringComparison.Ordinal) == true)
                {
                    name = name.Substring(5);
                }

                if (name.EndsWith(" Pool", StringComparison.Ordinal) == true)
                {
                    name = name.Substring(0, name.Length - 5);
                }

                return name;
            }
        }

        private void NotifyCapacity()
        {
            this.NotifyOfPropertyChange(nameof(CapacityText));
            this.NotifyOfPropertyChange(nameof(CapacityNote));
        }

        // The grid binds to text, never the raw float: the
        // float's default display ("1E+08") let an edit
        // become unparsable, which trapped focus in the
        // cell and blocked saving (Terry, build #591).
        // GridNumberText formats plain integers and parses
        // without ever throwing, so any edit commits — or
        // reverts to the stored value — and focus moves on.
        public string RemainingText
        {
            get { return GridNumberText.FormatAmount(this._Remaining); }
            set
            {
                float parsed;
                if (GridNumberText.TryParseAmount(value, out parsed) == true)
                {
                    this._Remaining = parsed;
                }

                this.NotifyOfPropertyChange(nameof(RemainingText));
                this.NotifyOfPropertyChange(nameof(Remaining));
                this.NotifyCapacity();
            }
        }

        public string SduLevelText
        {
            get { return GridNumberText.FormatCount(this._SduLevel); }
            set
            {
                int parsed;
                if (GridNumberText.TryParseCount(value, out parsed) == true)
                {
                    this._SduLevel = parsed;
                }

                this.NotifyOfPropertyChange(nameof(SduLevelText));
                this.NotifyOfPropertyChange(nameof(SduLevel));
                this.NotifyCapacity();
            }
        }

        public void ExportData()
        {
            this._Pool.Remaining = this._Remaining;
            this._Pool.SduLevel = this._SduLevel;
        }
    }
}
