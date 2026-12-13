using System.Globalization;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Where a window is, relative to the screen edge it is nearest to: a window in the right third of the screen keeps
    /// its distance to the right edge, one in the middle third its distance to the center, one in the left third its
    /// distance to the left edge (the same for top / middle / bottom). A window docked to an edge stays there when the
    /// resolution or the window's size changes, and a window at the top grows downwards.
    /// Screen pixels, origin bottom left. Plain floats: no Unity objects, so it can be tested on its own.
    /// </summary>
    internal struct ScreenAnchor
    {
        /// <summary>The reference line: 0 left / bottom edge, 0.5 center, 1 right / top edge</summary>
        internal float EdgeX;
        internal float EdgeY;
        /// <summary>
        /// Pixels from the reference line: to the window's left edge (left), its center (center, positive to the
        /// right / up), its right edge (right, positive inwards); the same vertically
        /// </summary>
        internal float OffsetX;
        internal float OffsetY;


        /// <summary>
        /// The anchor of a window whose bottom left corner is at x, y and that is width x height pixels large
        /// </summary>
        internal static ScreenAnchor FromRect(float x, float y, float width, float height, float screenWidth, float screenHeight)
        {
            ScreenAnchor anchor = new ScreenAnchor();
            Axis(x, width, screenWidth, out anchor.EdgeX, out anchor.OffsetX);
            Axis(y, height, screenHeight, out anchor.EdgeY, out anchor.OffsetY);
            return anchor;
        }


        /// <summary>
        /// The bottom left corner of a window of this size at this anchor (not clamped to the screen)
        /// </summary>
        internal void ToRect(float width, float height, float screenWidth, float screenHeight, out float x, out float y)
        {
            x = Position(EdgeX, OffsetX, width, screenWidth);
            y = Position(EdgeY, OffsetY, height, screenHeight);
        }


        private static void Axis(float start, float size, float screenSize, out float edge, out float offset)
        {
            float center = start + size / 2f;
            if (center < screenSize / 3f)
            {
                edge = 0f;
                offset = start;
            }
            else if (center > screenSize * 2f / 3f)
            {
                edge = 1f;
                offset = screenSize - (start + size);
            }
            else
            {
                edge = 0.5f;
                offset = center - screenSize / 2f;
            }
        }


        private static float Position(float edge, float offset, float size, float screenSize)
        {
            if (edge <= 0.25f)
            {
                return offset;
            }
            if (edge >= 0.75f)
            {
                return screenSize - offset - size;
            }
            return screenSize / 2f + offset - size / 2f;
        }


        /// <summary>"edgeX,offsetX,edgeY,offsetY"</summary>
        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0},{1:0.#},{2},{3:0.#}", EdgeX, OffsetX, EdgeY, OffsetY);
        }


        internal static bool TryParse(string text, out ScreenAnchor anchor)
        {
            anchor = new ScreenAnchor();
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            string[] parts = text.Split(',');
            if (parts.Length != 4)
            {
                return false;
            }
            float[] values = new float[4];
            for (int i = 0; i < 4; i++)
            {
                if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]))
                {
                    return false;
                }
            }
            anchor.EdgeX = values[0];
            anchor.OffsetX = values[1];
            anchor.EdgeY = values[2];
            anchor.OffsetY = values[3];
            return true;
        }
    }
}
