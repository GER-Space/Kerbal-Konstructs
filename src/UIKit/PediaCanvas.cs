using System;
using System.Collections.Generic;

namespace KerbalKonstructs.UIKit
{
    /// <summary>
    /// What a KSPedia page is drawn on: 1024 × 768 like KSP's own slides, measured from the top left corner. The game
    /// makes UI objects of it (PediaScreen); the pages themselves know nothing of Unity, so they can also be drawn
    /// outside the game (tools/kspedia, to look at them after a change).
    /// Colors are hex (rrggbb or rrggbbaa); text knows TextMeshPro's color, b and indent tags.
    /// Moved here from Foothold; a mod adds its chapter with API.AddKSPediaChapter.
    /// </summary>
    public abstract class PediaCanvas
    {
        public const float Width = 1024f;
        public const float Height = 768f;

        public enum Align { Left, Center, Right }

        public abstract void Box(float x, float y, float w, float h, string color);
        /// <summary>Text wraps in its box and shrinks a little when it doesn't fit; middle: centered between top and bottom</summary>
        public abstract void Text(float x, float y, float w, float h, string text, float size, string color, Align align = Align.Left, bool bold = false, bool middle = false);
        /// <summary>A texture of GameData, cropped to fill the box</summary>
        public abstract void Picture(float x, float y, float w, float h, string texture);
        /// <summary>A Kerbal Konstructs model's preview</summary>
        public abstract void Model(float x, float y, float w, float h, string model);
        /// <summary>A line with an arrow head at its end</summary>
        public abstract void Arrow(float x0, float y0, float x1, float y1, string color);


        public class Column
        {
            public string title;
            public float width;
            public Align align;

            public Column(string title, float width, Align align = Align.Left)
            {
                this.title = title;
                this.width = width;
                this.align = align;
            }
        }

        /// <summary>
        /// A table: a head and striped rows; a row is as high as its cells have lines (\n). A row with a single cell is
        /// a heading over the rows below it. Returns the y below it.
        /// </summary>
        public float Table(float x, float y, IList<Column> columns, IEnumerable<string[]> rows, float size = 16f, float line = 22f)
        {
            float width = 0f;
            foreach (Column column in columns)
            {
                width += column.width;
            }
            Box(x, y, width, line + 8f, Palette.Head);
            Cells(x, y, columns, null, size, line + 8f);
            y += line + 8f;
            bool odd = false;
            foreach (string[] row in rows)
            {
                if (row.Length == 1)
                {
                    Text(x + 8f, y, width - 16f, line + 4f, row[0], size, Palette.Accent, Align.Left, true, true);
                    y += line + 4f;
                    odd = false;
                    continue;
                }
                int lines = 1;
                foreach (string cell in row)
                {
                    lines = Math.Max(lines, (cell ?? "").Split('\n').Length);
                }
                float height = lines * line + 4f;
                Box(x, y, width, height - 1f, odd ? Palette.RowOdd : Palette.Row);
                Cells(x, y, columns, row, size, height);
                y += height;
                odd = !odd;
            }
            return y;
        }

        private void Cells(float x, float y, IList<Column> columns, string[] row, float size, float height)
        {
            for (int i = 0; i < columns.Count; i++)
            {
                Column c = columns[i];
                string text = row == null ? c.title : i < row.Length ? row[i] : "";
                if (!string.IsNullOrEmpty(text))
                {
                    Text(x + 8f, y, c.width - 16f, height, text, row == null ? size - 1f : size, row == null ? Palette.Muted : Palette.Text, c.align, false, true);
                }
                x += c.width;
            }
        }
    }


    /// <summary>The colors of the tables (PediaCanvas.Table) and of pages that want the same look</summary>
    public static class Palette
    {
        public const string Page = "1b2025";
        public const string Header = "262d33";
        public const string Panel = "262d33";
        public const string Head = "323b43";
        public const string Row = "232a30";
        public const string RowOdd = "2a3239";
        public const string Accent = "c8e66a";
        public const string Text = "dde2e6";
        public const string Muted = "9aa4ad";
        public const string Warn = "ffb060";
    }


    /// <summary>
    /// A KSPedia page of a mod's chapter (API.AddKSPediaChapter): its name (unique among all KSPedia screens), its title
    /// and how it is drawn (when it's opened: the numbers as they are now). A mod's pages may derive from it.
    /// </summary>
    public class PediaPage
    {
        public string name;
        public string title;
        public Action<PediaCanvas> draw;

        public PediaPage()
        {
        }

        public PediaPage(string name, string title, Action<PediaCanvas> draw)
        {
            this.name = name;
            this.title = title;
            this.draw = draw;
        }
    }
}
