using System.Windows.Controls;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class Bl1ProfileSectionView : UserControl
    {
        public Bl1ProfileSectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as Bl1ProfileSectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.ProfileHost, model.Profile);
            };
        }
    }
}
