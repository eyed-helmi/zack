using System.Linq;
using System.Windows.Media;

namespace Zack
{
    /// <summary>What the theme list needs to draw one entry.</summary>
    class ThemeCard
    {
        static readonly string[] AccentKeys = { "red", "yellow", "green", "cyan", "blue", "purple" };

        public ColorScheme Scheme { get; private set; }
        public string Name { get { return Scheme.Name; } }
        public Brush Background { get { return new SolidColorBrush(Scheme["background"]); } }
        public Brush Foreground { get { return new SolidColorBrush(Scheme["foreground"]); } }
        public Brush[] Accents { get { return AccentKeys.Select(k => (Brush)new SolidColorBrush(Scheme[k])).ToArray(); } }

        public ThemeCard(ColorScheme scheme)
        {
            Scheme = scheme;
        }
    }
}
