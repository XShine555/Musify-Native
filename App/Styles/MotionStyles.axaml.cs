using Avalonia.Markup.Xaml;
using StyleCollection = Avalonia.Styling.Styles;

namespace Musify.Native.Styles
{
    public sealed partial class MotionStyles : StyleCollection
    {
        public MotionStyles()
        {
            AvaloniaXamlLoader.Load(this);
        }
    }
}
