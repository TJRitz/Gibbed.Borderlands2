using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class OakProgressSectionView : UserControl
    {
        public OakProgressSectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                ErrorLog.LogAction("SECTION loaded OakProgressSectionView");
                var model = this.DataContext as OakProgressSectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.ProgressHost, model.Progress);
            };
        }
    }
}
