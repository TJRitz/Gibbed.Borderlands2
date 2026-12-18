// TJ's SaveFormats: typed WillowTwo save model. The property
// surface mirrors the save schema the games write; serialization
// runs through TjProtoSerializer.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using TJ.Borderlands.SaveFormats.Protobuf;

namespace TJ.Borderlands.SaveFormats.WillowTwo.Models
{
    [TjProtoContract]
    public class UIPreferencesData : INotifyPropertyChanged
    {
        private byte[] _CharacterName;
        private Color _PrimaryColor;
        private Color _SecondaryColor;
        private Color _TertiaryColor;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public byte[] CharacterName
        {
            get { return this._CharacterName; }
            set
            {
                if (EqualityComparer<byte[]>.Default.Equals(value, this._CharacterName) == false)
                {
                    this._CharacterName = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CharacterName)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public Color PrimaryColor
        {
            get { return this._PrimaryColor; }
            set
            {
                if (EqualityComparer<Color>.Default.Equals(value, this._PrimaryColor) == false)
                {
                    this._PrimaryColor = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PrimaryColor)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public Color SecondaryColor
        {
            get { return this._SecondaryColor; }
            set
            {
                if (EqualityComparer<Color>.Default.Equals(value, this._SecondaryColor) == false)
                {
                    this._SecondaryColor = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SecondaryColor)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public Color TertiaryColor
        {
            get { return this._TertiaryColor; }
            set
            {
                if (EqualityComparer<Color>.Default.Equals(value, this._TertiaryColor) == false)
                {
                    this._TertiaryColor = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TertiaryColor)));
                }
            }
        }
    }
}
