namespace ML.WinForms.Presentation.HoverCards
{
    /// <summary>
    /// gives dataset and performance cards the same frame, contrast and text alignment
    /// </summary>
    internal abstract class HoverCard(int dpi, Size size)
    {
        protected const TextFormatFlags BaseFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        protected const TextFormatFlags LineFlags = BaseFlags | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        protected const TextFormatFlags Wrap = BaseFlags | TextFormatFlags.WordBreak;

        protected Size Size { get; } = size;
        protected int Px(int units) => (int)Math.Round(units * dpi / 96d);

        public void Draw(Graphics graphics)
        {
            bool contrast = SystemInformation.HighContrast;
            graphics.Clear(contrast ? SystemColors.Window : InterfaceTheme.Paper);
            DrawContent(graphics, contrast);
            using var frame = new Pen(contrast ? SystemColors.WindowText : InterfaceTheme.Accent, Px(1));
            graphics.DrawRectangle(frame, 0, 0, Size.Width - 1, Size.Height - 1);
        }

        protected abstract void DrawContent(Graphics graphics, bool contrast);

        protected static void Fill(Graphics g, Color color, int x, int y, int width, int height)
        {
            using var brush = new SolidBrush(color);
            g.FillRectangle(brush, x, y, width, height);
        }

        protected static void Text(Graphics g, string text, Font font, Color color,
            int x, int y, int width, int height, bool right = false)
        {
            if (width <= 0 || height <= 0)
                return;

            TextRenderer.DrawText(g, text, font, new Rectangle(x, y, width, height), color,
                LineFlags | (right ? TextFormatFlags.Right : TextFormatFlags.Left));
        }
    }
}
