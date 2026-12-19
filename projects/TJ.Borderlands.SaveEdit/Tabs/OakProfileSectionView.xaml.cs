using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class OakProfileSectionView : UserControl
    {
        public OakProfileSectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                ErrorLog.LogAction("SECTION loaded OakProfileSectionView");
                var model = this.DataContext as OakProfileSectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.ProfileHost, model.Profile);
            };
        }
    }
}
