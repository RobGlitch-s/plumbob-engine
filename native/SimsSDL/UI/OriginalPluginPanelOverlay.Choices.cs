using SimsNative.Plugins;
using System.Globalization;
using Element = SimsSDL.Core.PanelDescription.Element;
using Kind = SimsSDL.Core.PanelDescription.Kind;
using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;
using Key = SimsSDL.LiveController.Key;
using static SimsSDL.UI.ClassicScrollbar;
using DrawItem = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

public sealed partial class OriginalPluginPanelOverlay
{
    private readonly ClassicScrollbar? _scrollbar, _familyScrollbar;
    private readonly Image _menuTiles, _radioStrip;
    private readonly Dictionary<string, int> _scrollOffsets = new(StringComparer.Ordinal);
    private Element? _dropdown, _choiceFocus;
    private CGPoint? _choicePointer;
    private (Element Item, double Offset)? _scrollDrag;
    private int _cursor;
    private bool _keyboard;

    internal readonly record struct ChoiceView(CGRect Area, CGRect Rows, CGRect Bar, int Pitch, int Count, int First, int Maximum, int PageSize = 0)
    {
        internal double ButtonHeight => Bar.Width == PickerWidth ? PickerHeight : ScrollbarButtonHeight;
        internal CGRect Row(int index) => PageSize > 0
            ? new(Rows.X + (index - First) * Pitch, Rows.Y, Pitch, Rows.Height)
            : new(Rows.X, Rows.Y + (index - First) * Pitch, Rows.Width, Pitch);
        internal int At(CGPoint point) => Contains(Rows, point)
            ? First + (int)((PageSize > 0 ? point.X - Rows.X : point.Y - Rows.Y) / Pitch) : -1;
        internal CGRect Arrow(bool next) => new(next ? Area.MaxX - 9 : Area.X, Area.Y + 5, 9, 49);
    }

    private int Selected(Element item)
    {
        string value = Value(item);
        var options = item.Options!;
        for (int i = 0; i < options.Length; i++)
            if (options[i].Value == value) return i;
        return -1;
    }

    internal ChoiceView ChoiceLayout(Element item, CGSize canvas)
    {
        var area = ElementRect(item, canvas);
        int total = item.Options!.Length;
        if (item.Kind == Kind.Inventory)
        {
            int tile = (int)OriginalGameplayLayout.InventoryTileSize.Width;
            int capacity = Math.Max(1, ((int)area.Width - 22) / tile);
            int last = (total - 1) / capacity * capacity;
            if (!_scrollOffsets.TryGetValue(item.Id, out int start)) start = Selected(item);
            int current = Math.Clamp(start, 0, last) / capacity * capacity;
            int visible = Math.Min(capacity, total - current);
            var slots = new CGRect(Math.Floor(area.MidX - capacity * tile * .5), area.Y, visible * tile, area.Height);
            return new(area, slots, default, tile, visible, current, last, capacity);
        }
        if (item.Kind == Kind.Radio)
            return new(area, area, default, PlumbobUI.RadioPitch, total, 0, 0);
        bool popup = item.Kind == Kind.Dropdown;
        bool family = item.Kind == Kind.FamilyList;
        int pitch = family ? PlumbobUI.FamilyRowHeight : _font.LineHeight + 3;
        int inset = family ? 0 : popup ? 6 : 4;
        if (popup)
        {
            double below = canvas.Height - area.MaxY;
            int height = Math.Min(6, total) * pitch + 2 * inset;
            bool up = below < height && area.Y > below;
            int room = Math.Max(1, (int)(((up ? area.Y : below) - 2 * inset) / pitch));
            height = Math.Min(height, room * pitch + 2 * inset);
            area = new(area.X, up ? area.Y - height : area.MaxY, area.Width, height);
        }
        var rows = area.InsetBy(inset, inset);
        int count = Math.Min(total, Math.Max(1, (int)rows.Height / pitch));
        int maximum = total - count;
        double width = family ? PickerWidth : ScrollbarWidth;
        var bar = maximum == 0 ? default : new CGRect(rows.MaxX - width, rows.Y, width, rows.Height);
        double reserve = family ? PlumbobUI.FamilyScrollReserve : ScrollbarReservedWidth;
        rows = new(rows.X, rows.Y, rows.Width - (maximum > 0 ? reserve : 0), count * pitch);
        if (!_scrollOffsets.TryGetValue(item.Id, out int first))
            first = Math.Max(0, Selected(item) - count + 1);
        return new(area, rows, bar, pitch, count, Math.Clamp(first, 0, maximum), maximum);
    }

    internal readonly record struct ChoiceTarget(string Text, CGRect Rect, string? Value, int? ScrollTo = null);

    internal IEnumerable<ChoiceTarget> ChoiceTargets(Element item, CGSize canvas)
    {
        if (item.Kind == Kind.Dropdown && item != _dropdown)
        {
            yield return new(item.AccessibilityLabel ?? item.Text ?? item.Id, ElementRect(item, canvas), null);
            yield break;
        }
        var view = ChoiceLayout(item, canvas);
        for (int i = view.First; i < view.First + view.Count; i++)
        {
            var option = item.Options![i];
            yield return new(option.Text, view.Row(i), option.Value);
        }
        if (view.Maximum == 0) yield break;
        string label = item.AccessibilityLabel ?? item.Id;
        if (view.PageSize > 0)
        {
            if (view.First > 0) yield return new(label + " previous page", view.Arrow(false), null, view.First - view.PageSize);
            if (view.First < view.Maximum) yield return new(label + " next page", view.Arrow(true), null, view.First + view.PageSize);
            yield break;
        }
        yield return new(label + " scroll up", new(view.Bar.X, view.Bar.Y, view.Bar.Width, view.ButtonHeight),
            null, Math.Max(0, view.First - 1));
        yield return new(label + " scroll down", new(view.Bar.X, view.Bar.MaxY - view.ButtonHeight, view.Bar.Width, view.ButtonHeight),
            null, Math.Min(view.Maximum, view.First + 1));
    }

    internal void SetFirst(Element item, ChoiceView view, int offset) =>
        _scrollOffsets[item.Id] = Math.Clamp(offset, 0, view.Maximum);

    private void Reveal(Element item, int index)
    {
        if (item.Kind == Kind.Radio) return;
        var view = ChoiceLayout(item, _choiceCanvas);
        SetFirst(item, view, view.PageSize > 0 ? index : Math.Clamp(view.First, index - view.Count + 1, index));
    }

    private CGSize _choiceCanvas = new(PanelDescription.LogicalWidth, PanelDescription.LogicalHeight);

    private void FocusChoice(Element item, bool keyboard)
    {
        _choiceFocus = item;
        _keyboard = keyboard;
        _cursor = Math.Max(0, Selected(item));
        if (keyboard) Reveal(item, _cursor);
    }

    private void Choose(Element item, int index)
    {
        _dropdown = null;
        _cursor = index;
        var value = item.Options![index].Value;
        Changed?.Invoke(item.Action!, value);
    }

    private bool PressChoice(Element item, CGPoint point, CGSize canvas)
    {
        _choiceCanvas = canvas;
        _choicePointer = point;
        _keyboard = false;
        if (_dropdown == null)
        {
            FocusChoice(item, false);
            if (item.Kind == Kind.Dropdown)
            {
                _dropdown = item;
                Reveal(item, _cursor);
                return true;
            }
        }
        var view = ChoiceLayout(item, canvas);
        if (view.PageSize > 0)
        {
            if (Contains(view.Arrow(false), point)) SetFirst(item, view, view.First - view.PageSize);
            else if (Contains(view.Arrow(true), point)) SetFirst(item, view, view.First + view.PageSize);
            else if (view.At(point) is >= 0 and var slot) Choose(item, slot);
            return true;
        }
        int offset = view.First;
        if (ApplyScrollbarClick(point, view.Bar, ref offset, view.Maximum, view.Count, view.ButtonHeight))
        {
            var thumb = ScrollbarThumbRect(view.Bar, view.First, view.Maximum, view.ButtonHeight);
            if (Contains(thumb, point)) _scrollDrag = (item, point.Y - thumb.Y);
            SetFirst(item, view, offset);
        }
        else if (view.At(point) is >= 0 and var index)
            Choose(item, index);
        else if (!Contains(view.Area, point))
            _choiceFocus = _dropdown = null;
        return true;
    }

    internal void ScrollChoices(CGPoint point, CGSize canvas, int step)
    {
        if (_scrollDrag != null) return;
        var item = _dropdown ?? ControlAt(point, canvas);
        if (item == null || _dropdown == null && item.Kind is not (Kind.Select or Kind.FamilyList or Kind.Inventory)) return;
        var view = ChoiceLayout(item, canvas);
        _keyboard = false;
        SetFirst(item, view, view.First + step * Math.Max(1, view.PageSize));
    }

    private bool ChoiceKey(Key key)
    {
        if (_choiceFocus is not { } item) return false;
        if (key is Key.Escape)
        {
            if (_dropdown == null) return false;
            _dropdown = null;
            FocusChoice(item, true);
            return true;
        }
        bool enter = key is Key.Enter or Key.Character { Value: " " };
        if (!enter && key is not (Key.Home or Key.End or Key.Up or Key.Down or Key.Left or Key.Right or Key.PageUp or Key.PageDown))
            return false;
        if (item.Kind == Kind.Dropdown && _dropdown == null)
        {
            _dropdown = item;
            FocusChoice(item, true);
            if (enter) return true;
        }
        _keyboard = true;
        int last = item.Options!.Length - 1;
        var layout = ChoiceLayout(item, _choiceCanvas);
        int page = Math.Max(layout.Count, layout.PageSize);
        _cursor = Math.Clamp(key switch
        {
            Key.Up or Key.Left => _cursor - 1,
            Key.Down or Key.Right => _cursor + 1,
            Key.PageUp => _cursor - page,
            Key.PageDown => _cursor + page,
            Key.Home => 0,
            Key.End => last,
            _ => _cursor
        }, 0, last);
        Reveal(item, _cursor);
        if (_dropdown == null || enter) Choose(item, _cursor);
        return true;
    }

    private (string Text, CGRect Rect)? MemberTip(string[] members, CGRect rect, CGPoint point)
    {
        for (int i = 0; i < members.Length; i++)
        {
            var slot = OriginalFamilyPickerLayout.MemberFrameRect(rect.Origin, i);
            if (slot.Contains(point) && _values.GetValueOrDefault(members[i] + PanelDescription.PortraitTipSuffix) is { Length: > 0 } name)
                return (name, slot);
        }
        return null;
    }

    private (string Text, CGRect Rect)? ChoiceTooltip(CGSize canvas)
    {
        if (_choicePointer is not { } point) return null;
        var item = _dropdown ?? Description.Elements.FirstOrDefault(e => e.Options != null && e.Id == Hovered);
        if (item == null || item.Tooltip != null && _dropdown == null) return null;
        var view = ChoiceLayout(item, canvas);
        bool combo = item.Kind == Kind.Dropdown && item != _dropdown;
        int index = combo ? Selected(item) : view.At(point);
        if (index < 0) return null;
        var rect = combo ? ElementRect(item, canvas) : view.Row(index);
        if (item.Kind == Kind.FamilyList) return MemberTip(item.Options![index].Members!, rect, point);
        var text = item.Options![index].Text;
        if (item.Kind == Kind.Inventory) return ($"{text} ×{item.Options[index].Count ?? 1}", rect);
        int inset = combo ? 32 : item.Kind == Kind.Radio ? 26 : 8;
        return _font.TextWidth(text) > rect.Width - inset ? (text, rect) : null;
    }

    private void DrawChoices(List<DrawItem> draws, Element item, CGSize canvas, bool popup)
    {
        _choiceCanvas = canvas;
        int selected = Selected(item);
        bool focus = _keyboard && item == _choiceFocus;
        if (item.Kind == Kind.Dropdown && !popup)
        {
            var field = ElementRect(item, canvas);
            bool lit = focus || Hovered == item.Id;
            draws.Add(new(ClassicUi.Well((int)field.Width, (int)field.Height), field));
            var arrow = _scrollbar!.Cell(_dropdown == item ? 0 : lit ? 5 : 4, standalone: true);
            draws.Add(new(arrow, new CGRect(field.MaxX - ScrollbarReservedWidth, field.Y + 1,
                ScrollbarWidth, ScrollbarButtonHeight), ClassicScrollbar.Whole));
            string text = selected < 0 ? item.Text ?? "" : item.Options![selected].Text;
            draws.Add(_ui.Label(text, new CGRect(field.X + 8, field.Y, field.Width - 32, field.Height),
                lit ? HoverTextColor : NormalTextColor));
            return;
        }
        var view = ChoiceLayout(item, canvas);
        if (item.Kind == Kind.Inventory)
        {
            var pointer = _dropdown == null && !focus ? _choicePointer : null;
            int hovered = pointer is { } pos ? view.At(pos) : -1;
            for (int i = view.First; i < view.First + view.Count; i++)
            {
                var option = item.Options![i];
                var icon = _inventoryIcons![option.Icon!];
                var count = _inventoryUi!.Label((option.Count ?? 1).ToString(CultureInfo.InvariantCulture), view.Row(i),
                    i == selected ? ((byte)0, (byte)255, (byte)255) : i == hovered ? HoverTextColor : NormalTextColor);
                var tile = ClassicUi.InventoryTile(view.Row(i), icon, 2, 1, count.Image, i == hovered);
                draws.Add(tile.Icon);
                draws.Add(tile.Count);
            }
            void Arrow(bool next)
            {
                var rect = view.Arrow(next);
                int state = pointer is { } p && Contains(rect, p) ? 2 : 0;
                draws.Add(ClassicUi.Frame(_inventoryArrows![next ? 1 : 0], rect, state));
            }
            if (view.First > 0) Arrow(false);
            if (view.First < view.Maximum) Arrow(true);
            return;
        }
        if (item.Kind == Kind.FamilyList)
        {
            var pointer = _dropdown == null && _scrollDrag == null && !focus ? _choicePointer : null;
            int hovered = pointer is { } pos ? view.At(pos) : -1;
            for (int i = view.First; i < view.First + view.Count; i++)
            {
                var option = item.Options![i];
                DrawFamilyRow(draws, view.Row(i), option.Text, option.Members!, selected == i, hovered == i);
            }
            if (view.Maximum > 0)
                _familyScrollbar!.Draw(view.Bar, view.First, view.Maximum, pointer, (image, rect) => draws.Add(new(image, rect, Whole)));
            return;
        }
        bool radio = item.Kind == Kind.Radio;
        var strip = radio && SimsBitmapFont.SharpTextEnabled
            ? SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderRadioStrip(20, SimsVectorUiKit.CurrentScale())) : _radioStrip;
        if (popup)
            ClassicUi.DrawPopupFrame(_menuTiles, view.Area, draws.Add);
        else if (!radio)
            draws.Add(new(ClassicUi.Well((int)view.Area.Width, (int)view.Area.Height), view.Area));
        int hot = focus ? _cursor : _choicePointer is { } p && (_dropdown == null || popup) ? view.At(p) : -1;
        for (int i = view.First; i < view.First + view.Count; i++)
        {
            var row = view.Row(i);
            var color = i == selected ? ((byte)0, (byte)255, (byte)255) : i == hot ? HoverTextColor : NormalTextColor;
            if (radio)
            {
                draws.Add(ClassicUi.Toggle(strip, new(row.X, row.Y + 2, 20, 20), i == selected, i == hot));
                row = new(row.X + 24, row.Y, row.Width - 26, row.Height);
            }
            else row = row.InsetBy(4, 0);
            draws.Add(_ui.Label(item.Options![i].Text, row, color));
        }
        if (view.Maximum == 0) return;
        _scrollbar!.Draw(view.Bar, view.First, view.Maximum, _dropdown == null || popup ? _choicePointer : null,
            (image, rect) => draws.Add(new(image, rect, ClassicScrollbar.Whole)));
    }
}
