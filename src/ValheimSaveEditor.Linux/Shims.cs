// Minimal stand-ins for the WPF namespaces the shared code imports. Only what the shared files actually use.
using AvColor = Avalonia.Media.Color;

namespace System.Windows
{
    public static class FontWeights
    {
        public static readonly Avalonia.Media.FontWeight Normal = Avalonia.Media.FontWeight.Normal;
        public static readonly Avalonia.Media.FontWeight SemiBold = Avalonia.Media.FontWeight.SemiBold;
        public static readonly Avalonia.Media.FontWeight Bold = Avalonia.Media.FontWeight.Bold;
    }
}

namespace System.Windows.Controls { internal static class _Shim { } }
namespace System.Windows.Input { internal static class _Shim { } }
namespace System.Windows.Controls.Primitives { internal static class _Shim { } }

namespace System.Windows.Media
{
    public static class ColorConverter
    {
        public static object ConvertFromString(string s) => AvColor.Parse(s);
    }
}

namespace System.Windows.Shapes
{
    public class Ellipse : Avalonia.Controls.Shapes.Ellipse
    {
        protected override Type StyleKeyOverride => typeof(Avalonia.Controls.Shapes.Ellipse);
    }
    public class Path : Avalonia.Controls.Shapes.Path
    {
        protected override Type StyleKeyOverride => typeof(Avalonia.Controls.Shapes.Path);
    }
}
