using System;

namespace Zack
{
    [Flags]
    enum Part
    {
        None = 0,
        Scheme = 1,
        FontFace = 2,
        FontSize = 4,
        Opacity = 8,
        Blur = 16,
        Image = 32,
        ImageOpacity = 64,
        Cursor = 128,
        Padding = 256,
        Retro = 512,
        All = 1023
    }

    /// <summary>Everything the app can change, independent of which terminal it ends up in.</summary>
    class Look
    {
        public ColorScheme Scheme;
        public string FontFace = "Cascadia Mono";
        public double FontSize = 12;
        public int Opacity = 100;
        public bool Blur;
        public string Image = "";
        public int ImageOpacity = 100;
        public string Cursor = "bar";
        public int Padding = 8;
        public bool Retro;

        public Look Clone()
        {
            return (Look)MemberwiseClone();
        }

        public Part Diff(Look other)
        {
            Part parts = Part.None;
            if (Scheme.Name != other.Scheme.Name || !Scheme.SameColors(other.Scheme)) parts |= Part.Scheme;
            if (FontFace != other.FontFace) parts |= Part.FontFace;
            if (FontSize != other.FontSize) parts |= Part.FontSize;
            if (Opacity != other.Opacity) parts |= Part.Opacity;
            if (Blur != other.Blur) parts |= Part.Blur;
            if (Image != other.Image) parts |= Part.Image;
            if (ImageOpacity != other.ImageOpacity) parts |= Part.ImageOpacity;
            if (Cursor != other.Cursor) parts |= Part.Cursor;
            if (Padding != other.Padding) parts |= Part.Padding;
            if (Retro != other.Retro) parts |= Part.Retro;
            return parts;
        }
    }
}
