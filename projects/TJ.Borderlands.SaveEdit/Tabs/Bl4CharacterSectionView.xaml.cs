using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class Bl4CharacterSectionView : UserControl
    {
        public Bl4CharacterSectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as Bl4CharacterSectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.CharacterHost, model.Character);
            };
        }
    }
}
