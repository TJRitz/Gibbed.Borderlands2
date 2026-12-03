/* Resources tab: every resource the save carries in one list.
 *
 * This is a new file written for the fork, not part of the original
 * software. Based on Gibbed's Borderlands 2 Save Editor
 * (Copyright (c) 2019 Rick), released under the zlib license:
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

// Added 2026-12-03 (Terry's ask): one Resources tab combining what
// was split across Black Market (ammo amounts) and Currency On Hand
// (money). Gibbed only exposed ammo pools buried in Raw; this tab
// lists every resource the save carries — ammo pools with their
// amounts, current maxes and safe maxes, plus every currency —
// with amounts editable in place.
//
// One implementation, two doors (same pattern as the Heads & Skins
// unlock): this view model owns no save data of its own. Ammo rows
// ARE the Black Market tab's row objects (same ResourceData
// entries, same safe-max math, same warnings), and currency
// properties forward to the Currency On Hand view model. Editing
// here and editing there write the same save fields, so the tabs
// can never disagree. Black Market keeps the upgrade buying;
// Resources is "how much do I have, let me change it".

using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Linq;
using Caliburn.Micro;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(ResourcesViewModel))]
    internal class ResourcesViewModel : PropertyChangedBase
    {
        // Stock caps the game itself enforces (the same values the
        // Game Patches currency-cap restore falls back to): cash
        // 99,999,999 and eridium/moonstone 500. The quick-max
        // buttons set exactly these; typing more is allowed and
        // the game trims it back on load unless the currency-cap
        // Game Patch is applied.
        public const int StockMaxCredits = 99999999;
        public const int StockMaxEridium = 500;

        private BlackMarketViewModel _BlackMarket;
        private CurrencyOnHandViewModel _Currency;

        [Import(typeof(BlackMarketViewModel))]
        public BlackMarketViewModel BlackMarket
        {
            get { return this._BlackMarket; }
            set
            {
                if (this._BlackMarket != value)
                {
                    if (this._BlackMarket != null)
                    {
                        ((INotifyCollectionChanged)this._BlackMarket.Upgrades)
                            .CollectionChanged -= this.OnAmmoRowsChanged;
                        ((PropertyChangedBase)this._BlackMarket).PropertyChanged -=
                            this.OnBlackMarketPropertyChanged;
                    }

                    this._BlackMarket = value;

                    if (this._BlackMarket != null)
                    {
                        ((INotifyCollectionChanged)this._BlackMarket.Upgrades)
                            .CollectionChanged += this.OnAmmoRowsChanged;
                        ((PropertyChangedBase)this._BlackMarket).PropertyChanged +=
                            this.OnBlackMarketPropertyChanged;
                    }

                    this.NotifyOfPropertyChange(nameof(AmmoRows));
                    this.NotifyOfPropertyChange(nameof(FillAmmoStatusText));
                }
            }
        }

        [Import(typeof(CurrencyOnHandViewModel))]
        public CurrencyOnHandViewModel Currency
        {
            get { return this._Currency; }
            set
            {
                if (this._Currency != value)
                {
                    if (this._Currency != null)
                    {
                        ((PropertyChangedBase)this._Currency).PropertyChanged -=
                            this.OnCurrencyPropertyChanged;
                    }

                    this._Currency = value;

                    if (this._Currency != null)
                    {
                        ((PropertyChangedBase)this._Currency).PropertyChanged +=
                            this.OnCurrencyPropertyChanged;
                    }

                    this.NotifyCurrencyChanged();
                }
            }
        }

        /// <summary>
        /// The ammo pools (plus any unknown resources the save
        /// carries), as the Black Market tab's own row objects —
        /// backpack/bank slot rows are not resources and stay out.
        /// </summary>
        public IEnumerable<BlackMarketRowViewModel> AmmoRows
        {
            get
            {
                if (this._BlackMarket == null)
                {
                    return Enumerable.Empty<BlackMarketRowViewModel>();
                }

                return this._BlackMarket.Upgrades
                    .Where(row => row.HasAmountField == true)
                    .ToList();
            }
        }

        public string FillAmmoStatusText
        {
            get
            {
                return this._BlackMarket == null
                    ? ""
                    : this._BlackMarket.FillAmmoStatusText;
            }
        }

        #region Currency forwarding
        public int Credits
        {
            get { return this._Currency == null ? 0 : this._Currency.Credits; }
            set
            {
                if (this._Currency != null)
                {
                    this._Currency.Credits = value;
                }
            }
        }

        public string EridiumLabel
        {
            get { return this._Currency == null ? "Eridium:" : this._Currency.EridiumLabel; }
        }

        public int Eridium
        {
            get { return this._Currency == null ? 0 : this._Currency.Eridium; }
            set
            {
                if (this._Currency != null)
                {
                    this._Currency.Eridium = value;
                }
            }
        }

        public bool ShowBl2Currencies
        {
            get { return this._Currency != null && this._Currency.ShowBl2Currencies; }
        }

        public int SeraphCrystals
        {
            get { return this._Currency == null ? 0 : this._Currency.SeraphCrystals; }
            set
            {
                if (this._Currency != null)
                {
                    this._Currency.SeraphCrystals = value;
                }
            }
        }

        public int TorgueTokens
        {
            get { return this._Currency == null ? 0 : this._Currency.TorgueTokens; }
            set
            {
                if (this._Currency != null)
                {
                    this._Currency.TorgueTokens = value;
                }
            }
        }
        #endregion

        #region Actions
        public void DoFillAmmo()
        {
            if (this._BlackMarket != null)
            {
                this._BlackMarket.DoFillAmmo();
            }
        }

        public void DoSafeMaxAll()
        {
            if (this._BlackMarket != null)
            {
                this._BlackMarket.DoSafeMaxAll();
            }
        }

        public void DoMaxCredits()
        {
            this.Credits = StockMaxCredits;
        }

        public void DoMaxEridium()
        {
            this.Eridium = StockMaxEridium;
        }
        #endregion

        private void OnAmmoRowsChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            this.NotifyOfPropertyChange(nameof(AmmoRows));
        }

        private void OnBlackMarketPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(BlackMarketViewModel.FillAmmoStatusText))
            {
                this.NotifyOfPropertyChange(nameof(FillAmmoStatusText));
            }
        }

        private void OnCurrencyPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            this.NotifyCurrencyChanged();
        }

        private void NotifyCurrencyChanged()
        {
            this.NotifyOfPropertyChange(nameof(Credits));
            this.NotifyOfPropertyChange(nameof(Eridium));
            this.NotifyOfPropertyChange(nameof(EridiumLabel));
            this.NotifyOfPropertyChange(nameof(ShowBl2Currencies));
            this.NotifyOfPropertyChange(nameof(SeraphCrystals));
            this.NotifyOfPropertyChange(nameof(TorgueTokens));
        }
    }
}
