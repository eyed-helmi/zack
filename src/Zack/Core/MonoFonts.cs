using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Zack
{
    static class MonoFonts
    {
        public static List<string> Installed()
        {
            return Fonts.SystemFontFamilies.Where(IsMonospaced).Select(f => f.Source)
                .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static bool IsMonospaced(FontFamily family)
        {
            try
            {
                GlyphTypeface face;
                var typeface = new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                if (!typeface.TryGetGlyphTypeface(out face) || face.Symbol) return false;

                double[] widths = "iW0.m".Select(c => Math.Round(face.AdvanceWidths[face.CharacterToGlyphMap[c]], 3)).ToArray();
                return widths.Distinct().Count() == 1;
            }
            catch (Exception)
            {
                // Broken font files and fonts without latin letters end up here.
                return false;
            }
        }
    }
}
