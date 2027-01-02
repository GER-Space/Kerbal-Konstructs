using UnityEngine;

namespace KerbalKonstructs.UIKit
{
    /// <summary>
    /// The colors of a window: Kit.Colors while it is built and refreshed (Window.Theme). Green is Foothold's (the
    /// kit's first look), Gold KSP's own (its tracking station rows, KK's launch site list).
    /// </summary>
    public class Theme
    {
        public Color Accent;
        public Color Text;
        public Color Muted;
        public Color Warn;
        public Color Caution;
        public Color Good;
        public Color Info;
        public Color Panel;
        public Color Row;
        public Color Track;
        public Color Selected;

        /// <summary>A green accent on blue grey (Foothold)</summary>
        public static readonly Theme Green = new Theme
        {
            Accent = Hex("c8e66a"),
            Text = Hex("dde2e6"),
            Muted = Hex("9aa4ad"),
            Warn = Hex("ff9040"),
            Caution = Hex("ffb060"),
            Good = Hex("6fcf6f"),
            Info = Hex("7fb4ff"),
            Panel = Hex("2b3238"),
            Row = Hex("30383f"),
            Track = Hex("1c2125"),
            Selected = Hex("4d5a2a")
        };

        /// <summary>KSP's gold accent on grey (its tracking station rows, KK's launch site list)</summary>
        public static readonly Theme Gold = new Theme
        {
            Accent = Hex("fcd900"),
            Text = Hex("e0e3e8"),
            Muted = Hex("b3b8bf"),
            Warn = Hex("ff9040"),
            Caution = Hex("ffb060"),
            Good = Hex("6fcf6f"),
            Info = Hex("7fb4ff"),
            Panel = Hex("2e3034"),
            Row = Hex("3c3f45"),
            Track = Hex("1e2023"),
            Selected = Hex("948a4d")
        };

        // not Kit.Hex: Kit's own start reads Theme.Green
        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            return color;
        }
    }
}
