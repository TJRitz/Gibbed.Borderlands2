using System.Windows.Controls;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class Bl1ProgressSectionView : UserControl
    {
        public Bl1ProgressSectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as Bl1ProgressSectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.ProgressHost, model.Progress);
            };
        }
    }
}
