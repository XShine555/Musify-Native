using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Pages.Admin.Common
{
    public partial class AdminRowActions : UserControl
    {
        public static readonly StyledProperty<ICommand?> EditCommandProperty =
            AvaloniaProperty.Register<AdminRowActions, ICommand?>(nameof(EditCommand));

        public static readonly StyledProperty<ICommand?> DeleteCommandProperty =
            AvaloniaProperty.Register<AdminRowActions, ICommand?>(nameof(DeleteCommand));

        public static readonly StyledProperty<string?> EditLabelProperty =
            AvaloniaProperty.Register<AdminRowActions, string?>(nameof(EditLabel));

        public static readonly StyledProperty<string?> DeleteLabelProperty =
            AvaloniaProperty.Register<AdminRowActions, string?>(nameof(DeleteLabel));

        public AdminRowActions()
        {
            InitializeComponent();
        }

        public ICommand? EditCommand
        {
            get => GetValue(EditCommandProperty);
            set => SetValue(EditCommandProperty, value);
        }

        public ICommand? DeleteCommand
        {
            get => GetValue(DeleteCommandProperty);
            set => SetValue(DeleteCommandProperty, value);
        }

        public string? EditLabel
        {
            get => GetValue(EditLabelProperty);
            set => SetValue(EditLabelProperty, value);
        }

        public string? DeleteLabel
        {
            get => GetValue(DeleteLabelProperty);
            set => SetValue(DeleteLabelProperty, value);
        }
    }
}
