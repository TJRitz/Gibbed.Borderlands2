using System.Windows.Controls;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class Bl1CharacterSectionView : UserControl
    {
        public Bl1CharacterSectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as Bl1CharacterSectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.CharacterHost, model.Character);
                SectionHost.Host(this.SkillsHost, model.Skills);
            };
        }
    }
}
