using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class Bl4ProgressSectionView : UserControl
    {
        public Bl4ProgressSectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as Bl4ProgressSectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.ProgressHost, model.Progress);
            };
        }
    }
}
