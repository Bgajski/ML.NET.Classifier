using System.Drawing.Text;
using System.Runtime.InteropServices;
using ML.Visualization;

namespace ML.WinForms.Presentation
{
    /// <summary>
    /// uses Nunito for the interface, Roboto for buttons and IBM Plex Sans for charts
    /// </summary>
    internal sealed class InterfaceFonts : IDisposable
    {
        private readonly BundledFontFamily _nunito = new("Nunito");
        private readonly BundledFontFamily _buttons = new("Roboto");
        private readonly BundledFontFamily _charts = new(ChartFonts.FamilyName);
        private bool _disposed;

        public InterfaceFonts()
        {
            var family = _nunito.Family;
            Charts = new ChartFonts(_charts.Family);
            Small = new Font(family, 10);
            SmallBold = new Font(Small, FontStyle.Bold);
            Notice = new Font(family, 9);
            PreviewHeader = new Font(family, 9, FontStyle.Bold);
            Action = new Font(family, 11);
            Button = new Font(_buttons.Family, 11);
            ButtonBold = new Font(_buttons.Family, 10.5f, FontStyle.Bold);
            Title = new Font(family, 11, FontStyle.Bold);
            Caption = new Font(family, 11.5f);
            Metric = new Font(family, 11.5f, FontStyle.Bold);
            Brand = new Font(family, 12, FontStyle.Bold);
            Heading = new Font(family, 12.5f, FontStyle.Bold);
            Hint = new Font(family, 13);
            Body = new Font(family, 12);
            BodyBold = new Font(Body, FontStyle.Bold);
            ParagraphGap = new Font(family, 4);
        }

        public ChartFonts Charts { get; }
        public Font Small { get; }
        public Font SmallBold { get; }
        public Font Notice { get; }
        public Font PreviewHeader { get; }
        public Font Action { get; }
        public Font Button { get; }
        public Font ButtonBold { get; }
        public Font Title { get; }
        public Font Caption { get; }
        public Font Metric { get; }
        public Font Brand { get; }
        public Font Heading { get; }
        public Font Hint { get; }
        public Font Body { get; }
        public Font BodyBold { get; }
        public Font ParagraphGap { get; }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            Charts.Dispose();
            Small.Dispose();
            SmallBold.Dispose();
            Notice.Dispose();
            PreviewHeader.Dispose();
            Action.Dispose();
            Button.Dispose();
            ButtonBold.Dispose();
            Title.Dispose();
            Caption.Dispose();
            Metric.Dispose();
            Brand.Dispose();
            Heading.Dispose();
            Hint.Dispose();
            Body.Dispose();
            BodyBold.Dispose();
            ParagraphGap.Dispose();

            // release the fonts before unregistering their families
            _charts.Dispose();
            _buttons.Dispose();
            _nunito.Dispose();
        }

        /// <summary>
        /// loads the bundled fonts for GDI controls and GDI+ charts
        /// </summary>
        private sealed class BundledFontFamily : IDisposable
        {
            private const uint FrPrivate = 0x10;
            private readonly PrivateFontCollection _collection = new();
            private readonly List<string> _registeredFiles = [];
            private readonly FontFamily[] _families;
            private bool _disposed;

            public BundledFontFamily(string name)
            {
                foreach (string weight in new[] { "Regular", "Bold" })
                {
                    string file = Path.Combine(AppContext.BaseDirectory, "Fonts", name, weight + ".ttf");
                    if (!File.Exists(file) || AddFontResourceExW(file, FrPrivate, IntPtr.Zero) == 0)
                        continue;

                    // track the GDI registration even if GDI+ cannot load the same file
                    _registeredFiles.Add(file);
                    try
                    {
                        _collection.AddFontFile(file);
                    }
                    catch (Exception ex) when (
                        ex is ArgumentException or IOException or UnauthorizedAccessException or ExternalException)
                    {
                        // fall back to the system font if either weight is missing
                        System.Diagnostics.Debug.WriteLine(ex.Message);
                    }
                }

                _families = _collection.Families;
                Family = _families.FirstOrDefault(family =>
                    family.Name == name
                    && family.IsStyleAvailable(FontStyle.Regular)
                    && family.IsStyleAvailable(FontStyle.Bold))
                    ?? Control.DefaultFont.FontFamily;
            }

            public FontFamily Family { get; }

            public void Dispose()
            {
                if (_disposed)
                    return;

                _disposed = true;

                foreach (var family in _families)
                    family.Dispose();

                _collection.Dispose();
                foreach (string file in _registeredFiles)
                    RemoveFontResourceExW(file, FrPrivate, IntPtr.Zero);
            }

            [DllImport("gdi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
            private static extern int AddFontResourceExW(string file, uint flags, IntPtr reserved);

            [DllImport("gdi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
            private static extern bool RemoveFontResourceExW(string file, uint flags, IntPtr reserved);
        }
    }
}
