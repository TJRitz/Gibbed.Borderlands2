using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class OakCharacterSectionView : UserControl
    {
        public OakCharacterSectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                ErrorLog.LogAction("SECTION loaded OakCharacterSectionView");
                var model = this.DataContext as OakCharacterSectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.CharacterHost, model.Character);
            };
        }
    }
}
