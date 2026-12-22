using SimsNative.Plugins;
using Key = SimsSDL.LiveController.Key;

namespace SimsSDL.UI;

internal sealed class BiographyEditor(SimsBitmapFont font, UIDevice device, ClassicScrollbar scrollbar, UITexture background)
{
    internal const int Width = 337, Height = 164;
    private readonly ClassicUi _ui = new(device, font);
    private readonly UITexture _selection = new(1, 1, [26, 86, 155, 255]);
    private readonly UITexture _cursor = new(1, 1, [222, 243, 255, 255]);
    private readonly List<(int Start, int End)> _lines = [];
    private int[] _offsets = [0], _widths = [0];
    private int _caret, _anchor, _scroll;
    private int? _column;
    private double? _thumb;
    private long _blink;
    private const int SideInset = 16, VerticalInset = 12, BarInset = 6;
    private const int FullTextWidth = Width - 2 * SideInset;
    private double TextWidth => MaxScroll > 0 ? FullTextWidth - ClassicScrollbar.ScrollbarWidth : FullTextWidth;
    private int Rows => Math.Max(1, (Height - 2 * VerticalInset) / font.LineHeight);
    private double TextX => Bounds.X + SideInset;
    private double TextY => Bounds.Y + VerticalInset;
    private int MaxScroll => Math.Max(0, _lines.Count - Rows);
    private int First => Math.Min(_caret, _anchor);
    private int Last => Math.Max(_caret, _anchor);
    private int Count => _offsets.Length - 1;
    private int Row => _lines.FindLastIndex(line => line.Start <= _caret);
    private CGRect Bar => new(Bounds.MaxX - BarInset - ClassicScrollbar.ScrollbarWidth, Bounds.Y + BarInset,
        ClassicScrollbar.ScrollbarWidth, Height - 2 * BarInset);
    internal CGRect Bounds { get; set; }
    internal bool Dragging { get; private set; }
    internal string Text { get; private set; } = "";
    internal string Selected => Text[_offsets[First].._offsets[Last]];

    internal void Reset(string text)
    {
        if (!PluginBiography.ValidText(text)) throw new ContentError("Invalid biography text");
        SetText(text, 0);
    }

    private void SetText(string text, int position)
    {
        Text = text;
        _offsets = [.. StringInfo.ParseCombiningCharacters(text), text.Length];
        _widths = new int[_offsets.Length];
        for (int i = 0; i < Count; i++)
        {
            int w = _widths[i];
            for (int j = _offsets[i]; j < _offsets[i + 1]; j++) w += font.Advance(text[j]);
            _widths[i + 1] = w;
        }
        Wrap(FullTextWidth);
        if (MaxScroll > 0) Wrap(TextWidth);
        Move(Array.FindIndex(_offsets, x => x >= position), false);
    }

    private void Wrap(double width)
    {
        _lines.Clear();
        int start = 0;
        while (true)
        {
            int end = start, space = start;
            while (end < Count && Text[_offsets[end]] != '\n')
            {
                if (end > start && _widths[end + 1] - _widths[start] >= width)
                {
                    if (space > start) end = space;
                    break;
                }
                if (char.IsWhiteSpace(Text[_offsets[end]])) space = end + 1;
                end++;
            }
            _lines.Add((start, end));
            if (end == Count) break;
            start = end + (Text[_offsets[end]] == '\n' ? 1 : 0);
        }
    }

    internal bool Insert(string value)
    {
        if (value.Length > PluginBiography.Limit * 2) return false;
        value = value.ReplaceLineEndings("\n");
        string result = Text[.._offsets[First]] + value + Text[_offsets[Last]..];
        if (!PluginBiography.ValidText(result)) return false;
        SetText(result, _offsets[First] + value.Length);
        return true;
    }

    internal void Scroll(int rows) => _scroll = Math.Clamp(_scroll + rows, 0, MaxScroll);

    private void Move(int position, bool extend)
    {
        _caret = Math.Clamp(position, 0, Count);
        if (!extend) _anchor = _caret;
        _column = null;
        _blink = Environment.TickCount64;
        _scroll = Math.Clamp(_scroll, Math.Max(0, Row - Rows + 1), Math.Min(Row, MaxScroll));
    }

    private int Hit(int row, double x)
    {
        var (start, end) = _lines[row];
        for (int i = start; i < end; i++)
            if (_widths[i] + _widths[i + 1] - 2 * _widths[start] > 2 * x) return i;
        return end < Count && Text[_offsets[end]] != '\n' ? end - 1 : end;
    }

    internal bool Handle(Key key, bool extend, bool shortcut)
    {
        if (shortcut && key is Key.Character ch)
        {
            switch (ch.Value.ToLowerInvariant())
            {
                case "a": _anchor = 0; Move(Count, true); break;
                case "c": if (First != Last) return SDL_SetClipboardText(Selected); break;
                case "x": if (First != Last) return SDL_SetClipboardText(Selected) && Insert(""); break;
                case "v":
                    nint ptr = SDL_GetClipboardText();
                    if (ptr == 0) return false;
                    try { return Marshal.PtrToStringUTF8(ptr) is { Length: > 0 } value && Insert(value); }
                    finally { SDL_free(ptr); }
            }
            return true;
        }
        switch (key)
        {
            case Key.Enter: return Insert("\n");
            case Key.Delete or Key.Backspace:
                if (First == Last) _anchor = Math.Clamp(_caret + (key is Key.Delete ? 1 : -1), 0, Count);
                return Insert("");
            case Key.Left: Move(!extend && First != Last ? First : _caret - 1, extend); break;
            case Key.Right: Move(!extend && First != Last ? Last : _caret + 1, extend); break;
            case Key.Home: Move(shortcut ? 0 : _lines[Row].Start, extend); break;
            case Key.End: Move(shortcut ? Count : Hit(Row, double.MaxValue), extend); break;
            case Key.Up or Key.Down or Key.PageUp or Key.PageDown:
                int x = _column ?? _widths[_caret] - _widths[_lines[Row].Start];
                int delta = key switch { Key.Up => -1, Key.Down => 1, Key.PageUp => -Rows, _ => Rows };
                Move(Hit(Math.Clamp(Row + delta, 0, _lines.Count - 1), x), extend);
                _column = x;
                break;
        }
        return true;
    }

    internal bool Press(CGPoint point, bool extend)
    {
        if (!Bounds.Contains(point)) return false;
        if (MaxScroll > 0 && Bar.Contains(point))
        {
            var thumb = ClassicScrollbar.ScrollbarThumbRect(Bar, _scroll, MaxScroll);
            if (thumb.Contains(point))
            {
                _thumb = point.Y - thumb.Y;
                Dragging = true;
            }
            else ClassicScrollbar.ApplyScrollbarClick(point, Bar, ref _scroll, MaxScroll, Rows);
        }
        else
        {
            Dragging = true;
            Move(Position(point), extend);
        }
        return true;
    }

    private int Position(CGPoint point)
    {
        int row = _scroll + (int)Math.Floor((point.Y - TextY) / font.LineHeight);
        return Hit(Math.Clamp(row, 0, _lines.Count - 1), point.X - TextX);
    }

    internal void Drag(CGPoint point, bool release)
    {
        if (_thumb is double offset)
        {
            double pos = (point.Y - offset - Bar.Y - ClassicScrollbar.ScrollbarButtonHeight) /
                (Bar.Height - 3 * ClassicScrollbar.ScrollbarButtonHeight);
            _scroll = (int)Math.Round(Math.Clamp(pos, 0, 1) * MaxScroll);
        }
        else Move(Position(point), true);
        if (release) { Dragging = false; _thumb = null; }
    }

    internal void Draw(CGPoint? pointer, Action<UITexture, CGRect, Vector4?> add)
    {
        var surface = SimsBitmapFont.SharpTextEnabled
            ? SimsVectorUiKit.ToTexture(SimsVectorUiKit.RenderWritingArea(Width, Height, SimsVectorUiKit.CurrentScale()))
            : background;
        add(surface, Bounds, null);
        int row = Row;
        for (int i = _scroll; i < Math.Min(_lines.Count, _scroll + Rows); i++)
        {
            var (start, end) = _lines[i];
            double X(int index) => TextX + _widths[index] - _widths[start];
            double y = TextY + (i - _scroll) * font.LineHeight;
            if (First < Last && Last > start && First <= end)
            {
                double left = X(Math.Max(First, start));
                add(_selection, new(left, y, Math.Min(TextX + TextWidth, X(Math.Min(Last, end)) + (Last > end ? 2 : 0)) - left, font.LineHeight), null);
            }
            if (end > start)
            {
                var label = _ui.Label(Text[_offsets[start].._offsets[end]], new(X(start), y, TextWidth, font.LineHeight), SimsVectorUiKit.TextNormal);
                add(label.Image.Texture, label.Rect, null);
            }
            if (i == row && First == Last && (Environment.TickCount64 - _blink) % 1000 < 550)
                add(_cursor, new(X(_caret), y, 1, font.LineHeight), null);
        }
        if (MaxScroll > 0) scrollbar.Draw(Bar, _scroll, MaxScroll, pointer, (image, rect) => add(image.Texture, rect, null));
    }
}
