using Avalonia.Controls;
using Musify.Native.Core.Pages.Setup;

namespace Musify.Native.Shell
{
    public partial class SetupView : UserControl
    {
        public SetupView(SetupViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
