using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components.Tracks
{
    public sealed partial class CompactSongRow : UserControl
    {
        public static readonly StyledProperty<ICommand?> CommandProperty =
            AvaloniaProperty.Register<CompactSongRow, ICommand?>(nameof(Command));

        public static readonly StyledProperty<object?> CommandParameterProperty =
            AvaloniaProperty.Register<CompactSongRow, object?>(nameof(CommandParameter));

        public static readonly StyledProperty<bool> ShowsNumberProperty =
            AvaloniaProperty.Register<CompactSongRow, bool>(nameof(ShowsNumber));

        public CompactSongRow()
        {
            InitializeComponent();
        }

        public ICommand? Command
        {
            get => GetValue(CommandProperty);
            set => SetValue(CommandProperty, value);
        }

        public object? CommandParameter
        {
            get => GetValue(CommandParameterProperty);
            set => SetValue(CommandParameterProperty, value);
        }

        public bool ShowsNumber
        {
            get => GetValue(ShowsNumberProperty);
            set => SetValue(ShowsNumberProperty, value);
        }
    }
}
