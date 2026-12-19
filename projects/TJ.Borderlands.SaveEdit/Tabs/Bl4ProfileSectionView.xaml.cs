using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class Bl4ProfileSectionView : UserControl
    {
        public Bl4ProfileSectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as Bl4ProfileSectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.ProfileHost, model.Profile);
            };
        }
    }
}
