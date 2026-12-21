using System.Numerics;
using static SimsNative.Plugins.PlumbobUI;
using SimsSDL;
using DrawItem = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

public sealed class OriginalOutfitPickerOverlay
{
    public abstract record Action
    {
        private Action() { }
        public sealed record Previous : Action;
        public sealed record Next : Action;
        public sealed record Buy(int Index) : Action;
        public sealed record Cancel : Action;
    }

    private enum Control
    {
        Previous = 0,
        Next = 1,
        Buy = 2,
        Cancel = 3
    }

    private static readonly Control[] AllControls =
    [
        Control.Previous,
        Control.Next,
        Control.Buy,
        Control.Cancel
    ];

    private static readonly (byte R, byte G, byte B) NormalTextColor = SimsVectorUiKit.TextNormal;
    private static readonly (byte R, byte G, byte B) PressedTextColor = SimsVectorUiKit.TextSelected;
    private static readonly (byte R, byte G, byte B) HoverTextColor = SimsVectorUiKit.TextHover;

    private readonly SimsBitmapFont _titleFont;
    private readonly SimsBitmapFont _buttonFont;
    private readonly OriginalGameplayOverlay.Image _frame;
    private readonly CGSize _frameEdge;
    private readonly OriginalGameplayOverlay.Image _button;
    internal ClassicMenuLayout Layout { get; }
    private readonly OriginalGameplayOverlay.Image _previousArrow;
    private readonly OriginalGameplayOverlay.Image _nextArrow;
    private readonly OriginalGameplayOverlay.Image _sharpPreviousArrow;
    private readonly OriginalGameplayOverlay.Image _sharpNextArrow;
    private readonly OriginalGameplayOverlay.Image _title;
    private readonly Dictionary<Control, OriginalGameplayOverlay.Image> _normalLabels;
    private readonly Dictionary<Control, OriginalGameplayOverlay.Image> _hoverLabels;
    private readonly Dictionary<Control, OriginalGameplayOverlay.Image> _pressedLabels;
    private readonly Dictionary<Control, string> _labelStrings;

    public string Token { get; }
    public bool Pet { get; }
    public IReadOnlyList<string> Names { get; }
    public int Index { get; private set; }
    public int? Hovered { get; private set; }
    public int? Pressed { get; private set; }

    public OriginalOutfitPickerOverlay(
        string token,
        bool pet,
        IReadOnlyList<string> names,
        GameContent content,
        SimsBitmapFont font,
        UIDevice device,
        OriginalUIStrings strings)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(strings);
        if (names.Count == 0)
        {
            throw new ArgumentException("Outfit picker requires at least one name.", nameof(names));
        }

        Token = token;
        Pet = pet;
        Names = names;

        SimsBitmapFont loadedTitleFont;
        try
        {
            loadedTitleFont = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_12.ffn"));
        }
        catch
        {
            loadedTitleFont = font;
        }

        _titleFont = loadedTitleFont;
        _buttonFont = font;

        OriginalGameplayOverlay.Image Upload(string path, bool magenta = false)
        {
            var bitmap = new SimsBitmap(content.Read(path));
            return OriginalGameplayOverlay.CreateImage(device, bitmap.Width, bitmap.Height, bitmap.Rgba, magenta: magenta);
        }

        _frame = Upload(ClassicUi.DialogFrameResource, magenta: true);
        _frameEdge = new CGSize(Math.Floor(_frame.Size.Width / 3.0), Math.Floor(_frame.Size.Height / 3.0));
        _button = Upload(ClassicUi.DialogButtonResource, magenta: true);

        _previousArrow = SimsVectorUiKit.AppearanceArrow(content, device, "left", false);
        _nextArrow = SimsVectorUiKit.AppearanceArrow(content, device, "right", false);
        _sharpPreviousArrow = SimsVectorUiKit.AppearanceArrow(content, device, "left", true);
        _sharpNextArrow = SimsVectorUiKit.AppearanceArrow(content, device, "right", true);

        string title = strings.OutfitText(pet, 4, pet ? "Please Select Your Pet" : "Please Select Outfit");
        _title = OriginalGameplayOverlay.Text(title, _titleFont, device, NormalTextColor);

        _labelStrings = new Dictionary<Control, string>
        {
            [Control.Next] = strings.OutfitText(pet, 0, pet ? "Next Pet" : "Next Outfit"),
            [Control.Previous] = strings.OutfitText(pet, 1, pet ? "Previous Pet" : "Previous Outfit"),
            [Control.Buy] = strings.OutfitText(pet, 2, pet ? "Buy Pet" : "Buy Outfit"),
            [Control.Cancel] = strings.OutfitText(pet, 3, "Cancel")
        };

        _normalLabels = new Dictionary<Control, OriginalGameplayOverlay.Image>();
        _hoverLabels = new Dictionary<Control, OriginalGameplayOverlay.Image>();
        _pressedLabels = new Dictionary<Control, OriginalGameplayOverlay.Image>();
        ReadOnlySpan<Control> buttonControls = [Control.Buy, Control.Cancel];
        foreach (var control in buttonControls)
        {
            string value = _labelStrings.TryGetValue(control, out var s) ? s : string.Empty;
            _normalLabels[control] = OriginalGameplayOverlay.Text(value, _buttonFont, device, NormalTextColor);
            _hoverLabels[control] = OriginalGameplayOverlay.Text(value, _buttonFont, device, HoverTextColor);
            _pressedLabels[control] = OriginalGameplayOverlay.Text(value, _buttonFont, device, PressedTextColor);
        }

        int inset = Math.Max(8, ClassicUi.ButtonCap(_button) - 10);
        double buyLabelWidth = _normalLabels.TryGetValue(Control.Buy, out var buyImg) ? buyImg.Size.Width : 0.0;
        double cancelLabelWidth = _normalLabels.TryGetValue(Control.Cancel, out var cancelImg) ? cancelImg.Size.Width : 0.0;
        var buy = ClassicUi.DialogButtonSize(buyLabelWidth, _button.Size.Height, inset);
        var cancel = ClassicUi.DialogButtonSize(cancelLabelWidth, _button.Size.Height, inset);
        double required = Math.Max(_title.Size.Width + 5, buy.Width + cancel.Width + 15);
        double width = required > 300 ? required + 10 : 300;
        double height = pet ? 300 : 400;
        double gap = Math.Floor((width - buy.Width - cancel.Width) / 3);
        double top = _title.Size.Height + 18, bottom = height - buy.Height - (pet ? 36 : 18);
        double arrowY = Math.Floor((top + bottom - ArrowHeight) / 2);
        double left = pet ? 9 : Math.Floor(width / 2 - 109 - ArrowWidth);
        double right = pet ? width - 9 - ArrowWidth : Math.Floor(width / 2 + 109);
        Layout = new(pet ? "petpicker" : "outfit", title, width, height);
        Layout.Place(Label("heading", title, 12, "center", "top"),
            new(Math.Floor((width - _title.Size.Width) / 2), 9, _title.Size.Width, _title.Size.Height));
        Layout.Place(PreviewWell("preview"), pet
            ? new(left + ArrowWidth + 9, top, Math.Max(60, right - left - ArrowWidth - 18), Math.Max(60, bottom - top))
            : new(Math.Floor(width / 2 - 100), Math.Floor((top + bottom - 300) / 2), 200, 300));
        Layout.Place(Arrow("previous", _labelStrings[Control.Previous], "left"), new(left, arrowY, ArrowWidth, ArrowHeight));
        Layout.Place(Arrow("next", _labelStrings[Control.Next], "right"), new(right, arrowY, ArrowWidth, ArrowHeight));
        Layout.Action("buy", _labelStrings[Control.Buy], gap, height - buy.Height - 9, buy);
        Layout.Action("cancel", _labelStrings[Control.Cancel], gap * 2 + buy.Width, height - buy.Height - 9, cancel);
    }

    public void Move(int delta)
    {
        Index = ((Index + delta) % Names.Count + Names.Count) % Names.Count;
    }

    private CGRect Panel(CGSize canvas) => Layout.Frame(canvas);
    public CGRect PreviewRect(CGSize canvas) => Layout.At("preview", Panel(canvas));
    private CGRect ControlRect(Control control, CGSize canvas) => Layout.At(control switch
    {
        Control.Previous => "previous", Control.Next => "next", Control.Buy => "buy", Control.Cancel => "cancel",
        _ => throw new ArgumentOutOfRangeException(nameof(control))
    }, Panel(canvas));

    public void Hover(CGPoint point, CGSize canvas)
    {
        Control? hit = null;
        foreach (var control in AllControls)
        {
            if (Names.Count == 1 && control is Control.Previous or Control.Next) continue;
            if (ContainsRect(ControlRect(control, canvas), point))
            {
                hit = control;
                break;
            }
        }

        Hovered = hit is { } c ? (int)c : null;
    }

    public void ClearHover()
    {
        Hovered = null;
        Pressed = null;
    }

    public bool BeginPress(CGPoint point, CGSize canvas)
    {
        Hover(point, canvas);
        Pressed = Hovered;
        return Pressed is not null;
    }

    internal bool BeginArrowPress(CGPoint point, CGSize canvas)
    {
        Hover(point, canvas);
        if ((Control?)Hovered is not (Control.Previous or Control.Next)) return false;
        Pressed = Hovered;
        return true;
    }

    internal bool EndArrowPress(CGPoint point, CGSize canvas)
    {
        Hover(point, canvas);
        bool accept = Pressed != null && Pressed == Hovered;
        EndPress();
        return accept;
    }

    public void EndPress()
    {
        Pressed = null;
    }

    public Action? Key(string key) => key switch
    {
        "\uf702" when Names.Count > 1 => new Action.Previous(),
        "\uf703" when Names.Count > 1 => new Action.Next(),
        "\r" or "\n" => new Action.Buy(Index),
        "\u001b" => new Action.Cancel(),
        _ => null
    };

    public (string Text, CGRect Rect)? Tooltip(CGSize canvas)
    {
        if (Hovered is not { } hoveredRaw || !Enum.IsDefined(typeof(Control), hoveredRaw))
        {
            return null;
        }

        var control = (Control)hoveredRaw;
        if (control is not (Control.Previous or Control.Next))
        {
            return null;
        }

        if (!_labelStrings.TryGetValue(control, out var text) || string.IsNullOrEmpty(text))
        {
            return null;
        }

        return (text, ControlRect(control, canvas));
    }

    public Action? Click(CGPoint point, CGSize canvas)
    {
        Pressed = null;
        Hover(point, canvas);
        return (Control?)Hovered switch
        {
            Control.Previous => new Action.Previous(),
            Control.Next => new Action.Next(),
            Control.Buy => new Action.Buy(Index),
            Control.Cancel => new Action.Cancel(),
            _ => null
        };
    }

    public IReadOnlyList<(string Label, CGRect Rect)> Controls(CGSize canvas)
    {
        var result = new List<(string Label, CGRect Rect)>(AllControls.Length);
        foreach (var control in AllControls)
        {
            string baseLabel = _labelStrings.TryGetValue(control, out var s) ? s : string.Empty;
            string fullLabel = baseLabel + (control == Control.Buy ? ": " + Names[Index] : string.Empty);
            result.Add((fullLabel, ControlRect(control, canvas)));
        }

        return result;
    }

    public IReadOnlyList<DrawItem> DrawItems(CGSize canvas)
    {
        var area = Panel(canvas);
        var whole = new Vector4(0f, 0f, 1f, 1f);
        var items = new List<DrawItem>();
        ClassicUi.DrawTiles(_frame, area, _frameEdge, items.Add);

        items.Add(new DrawItem(
            _title,
            Layout.At("heading", area),
            whole));

        ReadOnlySpan<Control> arrows = [Control.Previous, Control.Next];
        foreach (var control in arrows)
        {
            var box = ControlRect(control, canvas);
            var sheet = SimsBitmapFont.SharpTextEnabled
                ? control == Control.Previous ? _sharpPreviousArrow : _sharpNextArrow
                : control == Control.Previous ? _previousArrow : _nextArrow;
            int raw = (int)control;
            float uvX = Names.Count == 1 ? .75f : Hovered != raw ? 0f : Pressed == raw ? .25f : .50f;
            items.Add(new DrawItem(sheet, box, new Vector4(uvX, 0f, 0.25f, 1f)));
        }

        ReadOnlySpan<Control> buttons = [Control.Buy, Control.Cancel];
        foreach (var control in buttons)
        {
            var box = ControlRect(control, canvas);
            int raw = (int)control;
            bool isPressed = Pressed == raw;
            bool isHovered = Hovered == raw;
            ClassicUi.DrawDialogButton(box, ClassicUi.ButtonState(isHovered, isPressed), _button, items.Add);

            OriginalGameplayOverlay.Image? labelImage = null;
            if (isPressed && _pressedLabels.TryGetValue(control, out var pressedImg))
            {
                labelImage = pressedImg;
            }
            else if (isHovered && _hoverLabels.TryGetValue(control, out var hoverImg))
            {
                labelImage = hoverImg;
            }
            else if (_normalLabels.TryGetValue(control, out var normalImg))
            {
                labelImage = normalImg;
            }

            if (labelImage is { } label)
                items.Add(ClassicUi.Centered(label, box, isPressed ? 2 : 0));
        }

        return items;
    }

    private static bool ContainsRect(CGRect rect, CGPoint point) =>
        rect.Width > 0.0 && rect.Height > 0.0 &&
        point.X >= rect.MinX && point.X < rect.MaxX &&
        point.Y >= rect.MinY && point.Y < rect.MaxY;
}
