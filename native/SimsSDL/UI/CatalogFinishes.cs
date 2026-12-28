using SimsSimulation;
using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;
using Part = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

internal sealed record CatalogFinishes(uint Guid, StockFinishes Options)
{
    internal Image[]? Previews { get; set; }
    internal Part? Preview(int choice) => Previews == null || choice <= 0 || choice > Previews.Length ? null
        : new Part(Previews[choice - 1], new CGRect(CGPoint.Zero, Previews[choice - 1].Size));
}

public sealed partial class OriginalCatalogPopup
{
    private const int FinishHeight = 34, Step = 32;
    private readonly Lazy<Image> _selectedFinish = new(() => SimsVectorUiKit.FinishOutline(true, catalog: true));
    private readonly Lazy<Image> _hoveredFinish = new(() => SimsVectorUiKit.FinishOutline(false, catalog: true));
    private readonly Dictionary<string, Image> _finishLabels = [];
    internal CatalogFinishes? Finishes { get; set; }
    internal bool HoldingFinish { get; set; }
    internal int SelectedFinish { get; set; }
    internal int? HoveredFinish { get; set; }
    internal int? PressedFinish { get; set; }

    internal static CGRect FinishRow(CGSize canvas, double anchor, int count)
    {
        int width = Step * (count + 1);
        double left = OriginalUIScalingLayout.CatalogPopupOriginX(canvas.Width, anchorMidX: anchor);
        double x = Math.Clamp(Math.Round(anchor - width / 2), left + 14, left + 559 - width - 14);
        return new(x, canvas.Height - 100 - FinishHeight, width, FinishHeight);
    }

    internal int? FinishAt(CGPoint point, CGSize canvas)
    {
        if (Finishes == null || !IsFullyOpen || PlacementErrorText != null || _anchorMidX is not double anchor) return null;
        var row = FinishRow(canvas, anchor, Finishes.Options.Count);
        return row.Contains(point) ? Math.Clamp((int)((point.X - row.X) / Step), 0, Finishes.Options.Count) : null;
    }

    internal IEnumerable<(string Label, CGRect Rect)> FinishControls(CGSize canvas)
    {
        if (Finishes == null || !IsFullyOpen || _anchorMidX is not double anchor) yield break;
        var row = FinishRow(canvas, anchor, Finishes.Options.Count);
        for (int i = 0; i <= Finishes.Options.Count; i++)
            yield return (i == 0 ? "Original finish" : $"Finish {i}", new(row.X + i * Step, row.Y, Step, row.Height));
    }

    private void DrawFinishes(List<Part> parts, CGSize canvas, double left)
    {
        if (Finishes is not { } finishes || _anchorMidX is not double anchor || !IsFullyOpen) return;
        var row = FinishRow(canvas, anchor, Finishes.Options.Count);
        for (int i = 0; i <= Finishes.Options.Count; i++)
        {
            var rect = new CGRect(row.X + i * Step + 2, row.Y + 4, Step - 4, 22);
            int rgb = i == 0 ? 0x68a4b8 : FinishPalette.Colours[finishes.Options.Swatches[i - 1]].Rgb;
            int? accent = i > 0 && finishes.Options.Accents is { } accents ? FinishPalette.Colours[accents[i - 1]].Rgb : null;
            parts.Add(new(SimsVectorUiKit.CreationWells.ColourWell(52, 40, rgb, accent), rect));
            if (i == 0 && _thumbnail is { } icon)
            {
                double scale = Math.Min(21 / icon.Rect.Width, 16 / icon.Rect.Height);
                var w = Math.Round(icon.Rect.Width * scale);
                var h = Math.Round(icon.Rect.Height * scale);
                parts.Add(new(icon.Image, new(rect.MidX - w / 2, rect.MidY - h / 2, w, h), icon.UV));
            }
            if (i == SelectedFinish || i == HoveredFinish)
                parts.Add(new(i == SelectedFinish || i == PressedFinish ? _selectedFinish.Value : _hoveredFinish.Value,
                    rect.InsetBy(-1, -1)));
        }
        int shown = HoveredFinish ?? SelectedFinish;
        string label = shown == 0 ? "Original" : FinishPalette.Colours[finishes.Options.Swatches[shown - 1]].Name;
        if (shown > 0 && finishes.Options.Accents is { } pair)
            label += " & " + FinishPalette.Colours[pair[shown - 1]].Name;
        if (!_finishLabels.TryGetValue(label, out var text))
            _finishLabels[label] = text = OriginalGameplayOverlay.Text(label, _bodyFont, _device, (255, 255, 255));
        double x = row.MaxX + text.Size.Width + 22 < left + 559 ? row.MaxX + 8 : row.X - text.Size.Width - 8;
        parts.Add(new(text, new CGRect(new CGPoint(x, row.Y + Math.Floor((30 - text.Size.Height) / 2)), text.Size)));
    }
}
