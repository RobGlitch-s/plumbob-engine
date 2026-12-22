using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;
using Part = SimsSDL.UI.OriginalGameplayOverlay.Part;
using Key = SimsSDL.LiveController.Key;

namespace SimsSDL.UI;

internal sealed class SingleLineEditor(SimsBitmapFont font, UIDevice device, int limit = 256)
{
    private readonly ClassicUi _ui = new(device, font);
    private readonly Image _selection = new(new UITexture(1, 1, [26, 86, 155, 255]), new(1, 1));
    private readonly Image _cursor = new(new UITexture(1, 1, [222, 243, 255, 255]), new(1, 1));
    private int[] _offsets = [0], _widths = [0];
    private int _caret, _anchor, _start;
    private long _blink = Environment.TickCount64;
    private HouseholdCreationRequest.TextField? _field;
    private int Count => _offsets.Length - 1;
    private int First => Math.Min(_caret, _anchor);
    private int Last => Math.Max(_caret, _anchor);
    internal string Text { get; private set; } = "";
    internal string Selected => Text[_offsets[First].._offsets[Last]];
    internal bool Dragging { get; private set; }

    internal void Reset(string value, HouseholdCreationRequest.TextField? field = null)
    {
        _field = field;
        _start = 0;
        Dragging = false;
        Set(value, value.Length);
    }

    private void Set(string value, int position)
    {
        Text = value;
        _offsets = [.. StringInfo.ParseCombiningCharacters(value), value.Length];
        _widths = new int[_offsets.Length];
        for (int i = 0; i < Count; i++)
        {
            _widths[i + 1] = _widths[i];
            for (int j = _offsets[i]; j < _offsets[i + 1]; j++)
                _widths[i + 1] += font.Advance(value[j]);
        }
        Move(Array.FindIndex(_offsets, x => x >= position), false);
    }

    private void Move(int index, bool extend)
    {
        _caret = Math.Clamp(index, 0, Count);
        if (!extend) _anchor = _caret;
        _start = Math.Min(_start, _caret);
        _blink = Environment.TickCount64;
    }

    internal bool Insert(string value)
    {
        int begin = _offsets[First];
        string rest = Text.Remove(begin, _offsets[Last] - begin);
        if (value.Length > 0)
        {
            if (_field is { } field)
            {
                if (!HouseholdCreationRequest.CanInsert(value, rest, field)) return false;
            }
            else
            {
                value = ClassicUi.Append("", value, Math.Max(0, limit - rest.Length));
                if (value.Length == 0) return false;
            }
        }
        Set(rest.Insert(begin, value), begin + value.Length);
        return true;
    }

    internal void Handle(Key key, bool extend, bool shortcut)
    {
        if (shortcut && key is Key.Character ch)
        {
            switch (ch.Value.ToLowerInvariant())
            {
                case "a": _anchor = 0; Move(Count, true); break;
                case "c": if (First != Last) SDL_SetClipboardText(Selected); break;
                case "x": if (First != Last && SDL_SetClipboardText(Selected)) Insert(""); break;
                case "v":
                    nint ptr = SDL_GetClipboardText();
                    if (ptr == 0) break;
                    try { if (Marshal.PtrToStringUTF8(ptr) is { Length: > 0 } value) Insert(value); }
                    finally { SDL_free(ptr); }
                    break;
            }
            return;
        }
        switch (key)
        {
            case Key.Backspace or Key.Delete:
                if (First == Last) _anchor = Math.Clamp(_caret + (key is Key.Delete ? 1 : -1), 0, Count);
                Insert("");
                break;
            case Key.Left: Move(shortcut ? 0 : !extend && First < Last ? First : _caret - 1, extend); break;
            case Key.Right: Move(shortcut ? Count : !extend && First < Last ? Last : _caret + 1, extend); break;
            case Key.Home: Move(0, extend); break;
            case Key.End: Move(Count, extend); break;
        }
    }

    private int Reveal(double width)
    {
        bool Fits(int start, int end) => _widths[end] - _widths[start] < width && _offsets[end] - _offsets[start] <= 512;
        while (_start < _caret && !Fits(_start, _caret)) _start++;
        while (_start > 0 && Fits(_start - 1, Count)) _start--;
        int last = _start;
        while (last < Count && Fits(_start, last + 1)) last++;
        return last;
    }

    internal void Select(int anchor, int caret)
    {
        int Boundary(int offset) => Array.FindIndex(_offsets, x => x >= Math.Clamp(offset, 0, Text.Length));
        Move(Boundary(anchor), false);
        Move(Boundary(caret), true);
    }

    internal void Press(double x, CGRect bounds, bool extend)
    {
        Dragging = true;
        Move(Hit(x, bounds), extend);
    }

    private int Hit(double x, CGRect bounds)
    {
        int end = Reveal(bounds.Width);
        if (x < bounds.X) return _start - 1;
        if (x >= bounds.MaxX) return end + 1;
        double at = x - bounds.X + _widths[_start];
        for (int i = _start; i < end; i++)
            if (at * 2 < _widths[i] + _widths[i + 1]) return i;
        return end;
    }

    internal void Drag(double x, CGRect bounds, bool release)
    {
        if (!Dragging) return;
        Move(Hit(x, bounds), true);
        if (release) Dragging = false;
    }

    internal void CancelDrag() => Dragging = false;

    internal void Draw(CGRect bounds, Action<Part> add, bool focused = true)
    {
        int end = Reveal(bounds.Width);
        double X(int index) => bounds.X + _widths[Math.Clamp(index, _start, end)] - _widths[_start];
        double y = Math.Round(bounds.MidY - font.LineHeight / 2.0);
        if (focused && First != Last && X(Last) > X(First))
            add(new(_selection, new(X(First), y, X(Last) - X(First), font.LineHeight)));
        if (end > _start)
            add(_ui.Label(Text[_offsets[_start].._offsets[end]], bounds, SimsVectorUiKit.TextHover));
        if (focused && First == Last && (Environment.TickCount64 - _blink) % 1000 < 550)
            add(new(_cursor, new(X(_caret), y, 1, font.LineHeight)));
    }
}
