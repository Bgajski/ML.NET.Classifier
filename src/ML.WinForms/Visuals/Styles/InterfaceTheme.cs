using ML.Visualization;

namespace ML.WinForms.Presentation
{
    /// <summary>
    /// defines the colors for controls, metric tables and hover cards
    /// </summary>
    internal static class InterfaceTheme
    {
        public static readonly Color Ink = ChartPalette.Ink;
        public static readonly Color Paper = Color.White;
        public static readonly Color Canvas = Color.FromArgb(211, 229, 248);
        public static readonly Color Soft = Color.FromArgb(241, 246, 252);
        public static readonly Color Selected = Color.FromArgb(211, 234, 251);
        public static readonly Color Pressed = Color.FromArgb(182, 215, 241);
        public static readonly Color Line = Color.FromArgb(160, 180, 199);
        public static readonly Color Border = Color.FromArgb(72, 100, 124);
        public static readonly Color Heading = Color.FromArgb(8, 43, 80);
        public static readonly Color Accent = Color.FromArgb(16, 75, 121);
        public static readonly Color ActionHover = Color.FromArgb(12, 60, 101);
        public static readonly Color Danger = Color.FromArgb(137, 31, 48);
        public static readonly Color DangerHover = Color.FromArgb(113, 21, 37);
        public static readonly Color Red = Color.FromArgb(210, 29, 29);

        // use the same metric colors in the table and its hover cards
        public static readonly Color Precision = ChartPalette.PositivePrecision;
        public static readonly Color Recall = ChartPalette.PositiveRecall;
        public static readonly Color Accuracy = Color.FromArgb(23, 77, 112);
        public static readonly Color F1 = Color.FromArgb(92, 35, 140);
        public static readonly Color Reference = Color.FromArgb(64, 75, 90);
        public static readonly Color Cutoff = Color.FromArgb(149, 74, 0);
        public static readonly Color Feature = Color.FromArgb(0, 92, 101);
        public static readonly Color Loss = Color.FromArgb(136, 43, 84);
    }
}
