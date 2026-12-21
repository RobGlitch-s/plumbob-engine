using SimsNative.Plugins;
using static SimsNative.Plugins.PlumbobUI;

namespace SimsSDL.UI;

internal sealed class ClassicMenuLayout(string id, string title, double width, double height)
{
    private readonly Dictionary<string, (PluginControl Control, CGRect Bounds)> _items = new(StringComparer.Ordinal);
    internal CGSize Size { get; } = new(width, height);
    internal CGRect this[string key] => _items[key].Bounds;

    internal void Place(PluginControl control, CGRect bounds) => _items.Add(control.Id!, (control, bounds));

    internal void Include(ClassicMenuLayout child, CGPoint origin)
    {
        foreach (var (control, bounds) in child._items.Values)
            Place(control, bounds.OffsetBy(origin.X, origin.Y));
    }

    internal void Action(string key, string caption, double x, double y, CGSize size)
    {
        var button = size.Height == ButtonHeight && size.Width >= MinimumButtonWidth
            ? Button(key, caption, ButtonSize.Standard) : Button(key, caption);
        Place(button, new CGRect(x, y, size.Width, size.Height));
    }

    internal CGRect Frame(CGSize canvas, CGPoint? fallback = null)
    {
        var origin = fallback.HasValue && (canvas.Width <= 0 || canvas.Height <= 0)
            ? fallback.Value
            : new CGPoint(Math.Floor((canvas.Width - Size.Width) / 2), Math.Floor((canvas.Height - Size.Height) / 2));
        return new(origin, Size);
    }

    internal CGRect At(string key, CGRect panel) => this[key].OffsetBy(panel.X, panel.Y);

    internal PluginWindow Definition(string? panelMode = null)
    {
        var controls = _items.Values.Select(item =>
        {
            var (control, box) = item;
            int x = (int)Math.Floor(box.X), y = (int)Math.Floor(box.Y);
            if (control.Kind is "arrow" or "framedPortrait") return control.At(x, y);
            return control.At(x, y, (int)box.Width, control.Size.HasValue ? null : (int)box.Height);
        }).ToArray();
        return panelMode == null ? Panel(id, title, (int)Size.Width, (int)Size.Height, controls)
            : GameplayPanel(id, title, panelMode, controls);
    }
}
