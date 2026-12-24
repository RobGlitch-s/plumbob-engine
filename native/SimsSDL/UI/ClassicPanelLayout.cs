using SimsNative.Plugins;
using Kind = SimsSDL.Core.PanelDescription.Kind;

namespace SimsSDL.UI;

internal sealed class ClassicPanelLayout
{
    internal const string BodyFont = "UIGraphics/Fonts/variablesans_09.ffn";
    internal const string TitleFont = "UIGraphics/Fonts/variablesans_12.ffn";

    internal readonly record struct Caption(string[] Lines, string? Overflow);
    private readonly Dictionary<string, PanelDescription.Rect> _frames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Caption> _captions = new(StringComparer.Ordinal);

    internal int Height { get; }
    internal PanelDescription.Rect Frame(string id) => _frames[id];
    internal Caption Text(string id) => _captions[id];
    internal string? Overflow(string id) => _captions.GetValueOrDefault(id).Overflow;

    internal ClassicPanelLayout(PanelDescription panel, SimsBitmapFont font, IReadOnlyDictionary<string, string> values)
    {
        var window = panel.Window ?? throw new ArgumentException("Expected an automatic layout");
        var captions = new Dictionary<string, (string Text, int Width, List<string> Lines)>(StringComparer.Ordinal);
        foreach (var item in panel.Elements)
        {
            if (item.LabelStyle != null || item.Kind is not (Kind.Label or Kind.Checkbox or Kind.Button)) continue;
            int width = item.Frame.Width - (item.Kind switch
            {
                Kind.Button => Math.Min(PlumbobUI.ButtonMetrics(item.Size ?? ButtonSize.Standard).Inset * 2, item.Frame.Width / 2),
                Kind.Checkbox => PlumbobUI.CheckInset,
                _ => 0
            });
            string text = item.Kind == Kind.Checkbox ? Core.UiText.T(item.Text ?? "") : panel.DisplayText(item, values);
            List<string> lines;
            try { lines = font.WrappedLines(text, Math.Max(1, width)); }
            catch (ContentError) { lines = [text]; }
            captions.Add(item.Id, (text, width, lines));
        }

        int spare = (panel.Hud ? PlumbobUI.HudHeightLimit : PanelDescription.LogicalHeight) - panel.Frame.Height;
        var layout = window.Arrange((control, _) =>
        {
            if (!captions.TryGetValue(control.Id!, out var caption)) return 0;
            int extra = Math.Min(caption.Lines.Count - 1, spare / font.LineHeight) * font.LineHeight;
            spare -= extra;
            return (control.Kind == "button" ? PlumbobUI.ButtonHeight : PlumbobUI.MinimumRowHeight) + extra;
        });
        Height = layout.Height;
        foreach (var rect in layout.Controls)
        {
            string id = rect.Control.Id!;
            _frames.Add(id, new(rect.X, rect.Y, rect.Width, rect.Height));
            if (!captions.TryGetValue(id, out var caption)) continue;
            int height = rect.Control.Kind == "button" ? rect.Height - (PlumbobUI.ButtonHeight - font.LineHeight) : rect.Height;
            int count = Math.Min(caption.Lines.Count, Math.Max(1, height / font.LineHeight));
            var lines = caption.Lines.Take(count).ToArray();
            bool more = count < caption.Lines.Count;
            string last = ClassicUi.FitLine(font, lines[^1], caption.Width, more: more);
            bool overflow = more || last != lines[^1];
            lines[^1] = last;
            _captions.Add(id, new(lines, overflow ? caption.Text : null));
        }
    }
}
