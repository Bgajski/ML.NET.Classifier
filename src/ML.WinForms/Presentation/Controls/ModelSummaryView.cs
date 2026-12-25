using System.Text;

namespace ML.WinForms.Presentation
{
    /// <summary>
    /// adds vertical margins around the model description
    /// </summary>
    internal sealed class ModelSummaryView : Panel
    {
        internal ExplanationView Content { get; } = new()
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None
        };

        public ModelSummaryView()
        {
            BackColor = InterfaceTheme.Paper;
            BorderStyle = BorderStyle.FixedSingle;
            Padding = new Padding(0, 7, 0, 7);
            Controls.Add(Content);
        }

        internal void ConfigureText(InterfaceFonts fonts)
        {
            Font = fonts.Body;
            Content.ConfigureText(fonts);
        }

        internal void ClearExplanation() => Content.ClearExplanation();

        internal void Present(Explanation description, ResultPresentation? result = null, bool showGuide = false)
        {
            if (result == null)
            {
                Content.Present(description, InterfaceIcons.ModelSteps);
                return;
            }

            var summary = description with
            {
                ResultHeading = result.View.Title,
                ResultRows = result.GuideRows
            };
            Content.Present(summary, [.. InterfaceIcons.ModelSteps, .. result.GuideIcons],
                result.GuideCards, showGuide);
        }
    }

    /// <summary>
    /// keeps each section title inline and records its position for bold formatting
    /// </summary>
    internal readonly record struct ModelSummaryLayout(
        string Text,
        IReadOnlyList<(int Start, int Length)> Labels,
        int HeadingStart)
    {
        internal static ModelSummaryLayout Create(Explanation model)
        {
            var text = new StringBuilder();
            var labels = new List<(int, int)>();
            int Append(string title, string paragraph)
            {
                if (text.Length > 0)
                    text.Append("\n\n");

                int start = text.Length;
                labels.Add((start, title.Length));
                text.Append(paragraph);
                return start;
            }

            foreach (var section in model.ModelRows)
                Append(section.Title, section.InlineText);

            int headingStart = -1;
            if (model.ResultRows.Count > 0)
            {
                headingStart = Append(model.ResultHeading, model.ResultHeading);
                foreach (var row in model.ResultRows)
                    Append(row.Title, row.InlineText);
            }

            return new(text.ToString(), labels, headingStart);
        }
    }
}
