using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using SimsSDL;
using static SimsNative.Plugins.PlumbobUI;
using DrawItem = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

public sealed class OriginalSoundOptionsOverlay
{
    public readonly record struct VolumeChange(string Group, float Volume, float PreviousVolume);

    private readonly struct Slider
    {
        public string Group { get; init; }
        public string Id { get; init; }
        public string LabelId { get; init; }
        public string ValueId { get; init; }
        public string Label { get; init; }
        public OriginalGameplayOverlay.Image LabelImage { get; init; }
        public OriginalGameplayOverlay.Image EmbeddedLabelImage { get; init; }
        public OriginalGameplayOverlay.Image EmbeddedHoverLabelImage { get; init; }
        public OriginalGameplayOverlay.Image Off { get; init; }
        public OriginalGameplayOverlay.Image On { get; init; }
    }

    private readonly OriginalGameplayOverlay.Image _frame;
    private readonly OriginalGameplayOverlay.Image _body;
    private readonly OriginalGameplayOverlay.Image _button;
    private readonly UIDevice _device;
    private readonly OriginalUIStrings _strings;
    private readonly SimsBitmapFont _font;
    private readonly SimsBitmapFont _embeddedFont;
    private readonly SimsBitmapFont _titleFont;
    private readonly OriginalGameplayOverlay.Image _sliderOff;
    private readonly OriginalGameplayOverlay.Image _sliderOn;
    private List<Slider> _sliders = [];
    private OriginalGameplayOverlay.Image _buttonLabel;
    private OriginalGameplayOverlay.Image _buttonPressedLabel;
    private OriginalGameplayOverlay.Image _buttonHoverLabel;
    internal ClassicMenuLayout Layout { get; private set; } = null!;
    private ClassicMenuLayout? _embeddedLayout;
    private ClassicMenuLayout ActiveLayout => IsEmbedded ? _embeddedLayout! : Layout;
    private OriginalGameplayOverlay.Image _title;
    private List<OriginalGameplayOverlay.Image> _valueLabels = [];
    private readonly string _closeLabel;
    private readonly double _embeddedSliderWidth;

    private readonly Dictionary<string, float> _values = new(StringComparer.OrdinalIgnoreCase)
    {
        ["FX"] = 0.8f,
        ["MUSIC"] = 0.8f,
        ["VOX"] = 0.8f,
        ["AMBIENCE"] = 1f
    };

    public IReadOnlyDictionary<string, float> Volumes => _values;

    private string? _draggingGroup;
    private double? _embeddedTransitionStarted;
    private double _embeddedFadeInDelay;
    private bool _interfaceEffectsEnabled = true;

    public bool IsVisible { get; private set; }
    public bool HoveredClose { get; private set; }
    public bool PressedClose { get; private set; }
    public int? HoveredIndex { get; private set; }

    public (CGPoint Origin, CGSize Size)? EmbeddedRows { get; private set; }

    public bool IsDismissingEmbedded { get; private set; }

    public bool InterfaceEffectsEnabled
    {
        get => _interfaceEffectsEnabled;
        set
        {
            _interfaceEffectsEnabled = value;
            if (value) return;
            if (IsDismissingEmbedded)
            {
                Dismiss();
            }
            else
            {
                _embeddedTransitionStarted = null;
                _embeddedFadeInDelay = 0;
            }
        }
    }

    public bool IsEmbedded => EmbeddedRows is not null;
    public bool IsDragging => _draggingGroup is not null;

    public bool IsTransitioning
    {
        get
        {
            if (!InterfaceEffectsEnabled || !IsEmbedded || _embeddedTransitionStarted is not { } started) return false;
            var totalDuration = IsDismissingEmbedded ? 0.333 : _embeddedFadeInDelay + 0.333;
            return NowSeconds() - started < totalDuration;
        }
    }

    public OriginalSoundOptionsOverlay(GameContent content, SimsBitmapFont font, UIDevice device, OriginalUIStrings strings)
    {
        _device = device;
        _strings = strings;
        _font = font;
        _embeddedFont = TryLoadFont(content, "UIGraphics/Fonts/variablesans_09.ffn") ?? font;
        _titleFont = TryLoadFont(content, "UIGraphics/Fonts/variablesans_12.ffn") ?? font;

        OriginalGameplayOverlay.Image Upload(string path, bool transparent = false)
        {
            var bitmap = new SimsBitmap(content.Read(path));
            return OriginalGameplayOverlay.CreateImage(device, bitmap.Width, bitmap.Height, bitmap.Rgba, magenta: transparent);
        }

        _frame = Upload(ClassicUi.DialogFrameResource);
        _body = Upload("UIGraphics/Shared/Dlg/LBoxTile.bmp");
        _button = Upload(ClassicUi.DialogButtonResource, transparent: true);

        _sliderOff = Upload("UIGraphics/cpanel/Buttons/optslideroff.bmp", transparent: true);
        _sliderOn = Upload("UIGraphics/cpanel/Buttons/optslideron.bmp", transparent: true);

        _embeddedSliderWidth = OriginalUIStrings.Point(strings.OptionString(53, "(130;0)"))?.X ?? 130;
        _closeLabel = strings.OkButton();
        RefreshText();
    }

    public void RefreshText()
    {
        OriginalGameplayOverlay.Image TextImg(string value, SimsBitmapFont? useFont = null, (byte R, byte G, byte B)? color = null)
        {
            var f = useFont ?? _font;
            var c = color ?? ((byte)195, (byte)205, (byte)205);
            return OriginalGameplayOverlay.CreateImage(_device, f.RasterizeHiDpi(value, c));
        }

        (string Group, string Label)[] rows =
        [
            ("FX", _strings.SoundEffectVolume()),
            ("MUSIC", _strings.SoundMusicVolume()),
            ("VOX", _strings.SoundVoiceVolume())
        ];

        _sliders = new List<Slider>(rows.Length);
        foreach (var row in rows)
        {
            string id = row.Group.ToLowerInvariant();
            _sliders.Add(new Slider
            {
                Group = row.Group, Id = id, LabelId = id + "label", ValueId = id + "value",
                Label = row.Label,
                LabelImage = TextImg(row.Label),
                EmbeddedLabelImage = TextImg(row.Label, _embeddedFont, SimsVectorUiKit.TextNormal),
                EmbeddedHoverLabelImage = TextImg(row.Label, _embeddedFont, SimsVectorUiKit.TextHover),
                Off = _sliderOff,
                On = _sliderOn
            });
        }

        _title = TextImg(_strings.SoundOptionsTitle(), _titleFont, SimsVectorUiKit.TextNormal);
        _buttonLabel = TextImg(_closeLabel, _titleFont, SimsVectorUiKit.TextNormal);
        _buttonPressedLabel = TextImg(_closeLabel, _titleFont, SimsVectorUiKit.TextSelected);
        _buttonHoverLabel = TextImg(_closeLabel, _titleFont, SimsVectorUiKit.TextHover);
        Layout = ArrangeRows(null);
        if (EmbeddedRows is { } rowsArea) _embeddedLayout = ArrangeRows(rowsArea.Size.Height);

        _valueLabels = new List<OriginalGameplayOverlay.Image>(11);
        for (var i = 0; i <= 10; i++)
        {
            _valueLabels.Add(TextImg(i + "/10"));
        }
    }

    private static SimsBitmapFont? TryLoadFont(GameContent content, string path)
    {
        try
        {
            return new SimsBitmapFont(content.Read(path));
        }
        catch
        {
            return null;
        }
    }

    private static double NowSeconds() =>
        Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    public void Show() => IsVisible = true;

    internal void PlaceEmbedded(ClassicMenuLayout parent, (CGPoint Origin, CGSize Size) rows)
    {
        var offset = EmbeddedOrigin(rows.Origin);
        parent.Include(ArrangeRows(rows.Size.Height), new(offset.X, parent.Size.Height - 150 + offset.Y));
    }

    private static CGPoint EmbeddedOrigin(CGPoint origin) =>
        new(OriginalOptionsPanelOverlay.SubpanelOrigin.X + origin.X, OriginalOptionsPanelOverlay.SubpanelOrigin.Y + origin.Y);

    public void ShowEmbedded((CGPoint Origin, CGSize Size) rows, bool afterFadeOut = false)
    {
        EmbeddedRows = (EmbeddedOrigin(rows.Origin), rows.Size);
        _embeddedLayout = ArrangeRows(rows.Size.Height);
        IsVisible = true;
        IsDismissingEmbedded = false;
        _embeddedFadeInDelay = InterfaceEffectsEnabled && afterFadeOut ? 0.333 : 0.0;
        _embeddedTransitionStarted = InterfaceEffectsEnabled ? NowSeconds() : null;
    }

    public void HideEmbedded()
    {
        if (!IsEmbedded || IsDismissingEmbedded) return;
        _draggingGroup = null;
        HoveredClose = false;
        PressedClose = false;
        HoveredIndex = null;
        if (!InterfaceEffectsEnabled)
        {
            Dismiss();
            return;
        }
        _embeddedFadeInDelay = 0.0;
        IsDismissingEmbedded = true;
        _embeddedTransitionStarted = NowSeconds();
    }

    public void Dismiss()
    {
        IsVisible = false;
        EmbeddedRows = null;
        _embeddedTransitionStarted = null;
        _embeddedFadeInDelay = 0.0;
        IsDismissingEmbedded = false;
        _draggingGroup = null;
        HoveredClose = false;
        PressedClose = false;
        HoveredIndex = null;
    }

    public void UpdateVolumes(IReadOnlyDictionary<string, object?> raw)
    {
        foreach (var group in _values.Keys.ToList())
        {
            if (raw.TryGetValue(group, out var entry) && TryConvertFloat(entry, out var volume) && float.IsFinite(volume))
            {
                _values[group] = Math.Clamp(volume, 0f, 1f);
            }
        }
    }

    public void UpdateVolumes(IReadOnlyDictionary<string, float> raw)
    {
        foreach (var group in _values.Keys.ToList())
        {
            if (raw.TryGetValue(group, out var volume) && float.IsFinite(volume))
            {
                _values[group] = Math.Clamp(volume, 0f, 1f);
            }
        }
    }

    private static bool TryConvertFloat(object? value, out float result)
    {
        switch (value)
        {
            case float f:
                result = f;
                return true;
            case double d:
                result = (float)d;
                return true;
            case int i:
                result = i;
                return true;
            case long l:
                result = l;
                return true;
            case decimal m:
                result = (float)m;
                return true;
            case JsonElement je when je.ValueKind == JsonValueKind.Number && je.TryGetSingle(out var jf):
                result = jf;
                return true;
            default:
                result = 0f;
                return false;
        }
    }

    public void Restore(VolumeChange change)
    {
        if (!_values.TryGetValue(change.Group, out var current) || current != change.Volume) return;
        _values[change.Group] = change.PreviousVolume;
    }

    public VolumeChange? PointerDown(CGPoint point, CGSize canvas, double scale)
    {
        if (!IsVisible || IsDismissingEmbedded) return null;
        var local = new CGPoint(point.X / scale, point.Y / scale);
        var logical = new CGSize(canvas.Width / scale, canvas.Height / scale);
        if (!IsEmbedded && Contains(CloseRect(logical), local))
        {
            PressedClose = true;
            HoveredClose = true;
            _draggingGroup = null;
            return null;
        }
        PressedClose = false;
        _draggingGroup = GroupAt(point, canvas, scale);
        return UpdatePointer(point, canvas, scale);
    }

    public VolumeChange? PointerDragged(CGPoint point, CGSize canvas, double scale)
    {
        if (!IsVisible || IsDismissingEmbedded) return null;
        if (PressedClose)
        {
            var local = new CGPoint(point.X / scale, point.Y / scale);
            var logical = new CGSize(canvas.Width / scale, canvas.Height / scale);
            HoveredClose = Contains(CloseRect(logical), local);
            return null;
        }
        return UpdatePointer(point, canvas, scale);
    }

    public VolumeChange? PointerUp(CGPoint point, CGSize canvas, double scale)
    {
        if (!IsVisible || IsDismissingEmbedded) return null;
        var local = new CGPoint(point.X / scale, point.Y / scale);
        var logical = new CGSize(canvas.Width / scale, canvas.Height / scale);
        if (PressedClose)
        {
            PressedClose = false;
            var inside = !IsEmbedded && Contains(CloseRect(logical), local);
            HoveredClose = inside;
            if (inside) Dismiss();
            return null;
        }
        var change = UpdatePointer(point, canvas, scale);
        _draggingGroup = null;
        return change;
    }

    public VolumeChange? Click(CGPoint point, CGSize canvas, double scale)
    {
        if (!IsVisible || IsDismissingEmbedded) return null;
        var local = new CGPoint(point.X / scale, point.Y / scale);
        var logicalCanvas = new CGSize(canvas.Width / scale, canvas.Height / scale);
        if (!IsEmbedded && Contains(CloseRect(logicalCanvas), local))
        {
            Dismiss();
            return null;
        }
        if (GroupAt(point, canvas, scale) is { } group)
        {
            _draggingGroup = group;
            try
            {
                return UpdatePointer(point, canvas, scale);
            }
            finally
            {
                _draggingGroup = null;
            }
        }
        return null;
    }

    public void Hover(CGPoint point, CGSize canvas, double scale)
    {
        if (!IsVisible || IsDismissingEmbedded)
        {
            HoveredIndex = null;
            return;
        }
        var local = new CGPoint(point.X / scale, point.Y / scale);
        var logical = new CGSize(canvas.Width / scale, canvas.Height / scale);
        HoveredClose = Contains(CloseRect(logical), local);
        HoveredIndex = RowIndex(local, logical);
    }

    public int? RowIndex(CGPoint local, CGSize canvas)
    {
        if (!IsVisible || IsDismissingEmbedded || !IsEmbedded) return null;
        var panel = PanelRect(canvas);
        for (var index = 0; index < _sliders.Count; index++)
        {
            var label = LabelRect(index, panel);
            var track = TrackRect(index, panel);
            var rowRect = Inset(Union(label, track), -4, -4);
            if (Contains(rowRect, local)) return index;
        }
        return null;
    }

    public bool Contains(CGPoint point, CGSize canvas, double scale)
    {
        if (!IsVisible || IsDismissingEmbedded) return false;
        var local = new CGPoint(point.X / scale, point.Y / scale);
        var logical = new CGSize(canvas.Width / scale, canvas.Height / scale);
        return Contains(PanelRect(logical), local);
    }

    public List<(string Label, CGRect Rect)> Controls(CGSize canvas)
    {
        if (!IsVisible || IsDismissingEmbedded) return [];
        var panel = PanelRect(canvas);
        var result = new List<(string Label, CGRect Rect)>(_sliders.Count * 12 + 1);
        for (var index = 0; index < _sliders.Count; index++)
        {
            result.Add((_sliders[index].Label, LabelRect(index, panel)));
        }
        for (var index = 0; index < _sliders.Count; index++)
        {
            var slider = _sliders[index];
            var track = TrackRect(index, panel);
            var thumbWidth = slider.Off.Size.Width / 4.0;
            var valueWidth = track.Width - thumbWidth;
            for (var step = 0; step <= 10; step++)
            {
                result.Add((
                    slider.Label + " volume " + step + " of 10",
                    new CGRect(track.MinX + step * valueWidth / 10.0 - 10, track.MinY - 8, 20, 30)));
            }
        }
        if (!IsEmbedded)
        {
            result.Add((_closeLabel, CloseRect(canvas)));
        }
        return result;
    }

    public List<DrawItem> DrawItems(CGSize canvas)
    {
        if (!IsVisible) return [];
        var embeddedOpacity = 1f;
        if (IsEmbedded && _embeddedTransitionStarted is { } started)
        {
            var elapsed = NowSeconds() - started;
            if (IsDismissingEmbedded)
            {
                var progress = Math.Clamp((float)(elapsed / 0.333), 0f, 1f);
                embeddedOpacity = 1f - progress;
                if (progress >= 1f)
                {
                    _embeddedTransitionStarted = null;
                    _embeddedFadeInDelay = 0.0;
                    IsVisible = false;
                    EmbeddedRows = null;
                    IsDismissingEmbedded = false;
                    return [];
                }
            }
            else
            {
                if (elapsed <= _embeddedFadeInDelay)
                {
                    return [];
                }
                var progress = Math.Clamp((float)((elapsed - _embeddedFadeInDelay) / 0.333), 0f, 1f);
                embeddedOpacity = progress;
                if (progress >= 1f)
                {
                    _embeddedTransitionStarted = null;
                    _embeddedFadeInDelay = 0.0;
                }
            }
        }

        var panel = PanelRect(canvas);
        var items = new List<DrawItem>();
        if (!IsEmbedded)
        {
            ClassicUi.DrawTiles(_frame, panel, new(10, 10), items.Add);
            var contentRect = Inset(panel, 12, 12);
            items.Add(new DrawItem(_body, contentRect, new Vector4(0f, 0f, 1f, 1f)));
            items.Add(new DrawItem(
                _title,
                Layout.At("heading", panel),
                new Vector4(0f, 0f, 1f, 1f)));
        }

        for (var index = 0; index < _sliders.Count; index++)
        {
            var slider = _sliders[index];
            var track = TrackRect(index, panel);
            var labelImg = IsEmbedded
                ? (HoveredIndex == index ? slider.EmbeddedHoverLabelImage : slider.EmbeddedLabelImage)
                : slider.LabelImage;
            items.Add(new DrawItem(labelImg, LabelRect(index, panel), new Vector4(0f, 0f, 1f, 1f)));

            var value = _values.TryGetValue(slider.Group, out var v) ? v : 1f;
            var texture = value > 0.0001f ? slider.On : slider.Off;
            var segment = texture.Size.Width / 4.0;
            ClassicUi.DrawSlider(texture, track, segment, value, items.Add, MidpointRounding.AwayFromZero);

            if (!IsEmbedded)
            {
                var valueIdx = Math.Clamp((int)Math.Round(value * 10.0, MidpointRounding.AwayFromZero), 0, 10);
                var valueImage = _valueLabels[valueIdx];
                var area = Layout.At(slider.ValueId, panel);
                items.Add(new DrawItem(valueImage, new CGRect(area.X, area.MidY - valueImage.Size.Height / 2,
                    valueImage.Size.Width, valueImage.Size.Height)));
            }
        }

        if (IsEmbedded)
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                items[i] = new DrawItem(item.Image, item.Rect, item.UV, embeddedOpacity);
            }
            return items;
        }

        var close = CloseRect(canvas);
        var closeState = ClassicUi.ButtonState(HoveredClose, PressedClose && HoveredClose);
        ClassicUi.DrawDialogButton(close, closeState, _button, items.Add);
        var closeText = closeState == 1 ? _buttonPressedLabel : closeState == 2 ? _buttonHoverLabel : _buttonLabel;
        items.Add(ClassicUi.Centered(closeText, close));
        return items;
    }

    private VolumeChange? UpdatePointer(CGPoint point, CGSize canvas, double scale)
    {
        if (_draggingGroup is not { } group) return null;
        var local = new CGPoint(point.X / scale, point.Y / scale);
        var index = _sliders.FindIndex(s => string.Equals(s.Group, group, StringComparison.Ordinal));
        if (index < 0) return null;
        var track = TrackRect(index, PanelRect(new CGSize(canvas.Width / scale, canvas.Height / scale)));
        var thumbWidth = _sliders[index].Off.Size.Width / 4.0;
        var valueWidth = Math.Max(1, track.Width - thumbWidth);
        var step = Math.Clamp((int)Math.Round((local.X - track.MinX) / valueWidth * 10.0, MidpointRounding.AwayFromZero), 0, 10);
        var volume = step / 10.0f;
        var previousVolume = _values.TryGetValue(group, out var pv) ? pv : 1f;
        if (MathF.Abs(previousVolume - volume) <= 0.0001f) return null;
        _values[group] = volume;
        return new VolumeChange(group, volume, previousVolume);
    }

    private string? GroupAt(CGPoint point, CGSize canvas, double scale)
    {
        var logical = new CGSize(canvas.Width / scale, canvas.Height / scale);
        var local = new CGPoint(point.X / scale, point.Y / scale);
        var panel = PanelRect(logical);
        for (var i = 0; i < _sliders.Count; i++)
        {
            if (Contains(Inset(TrackRect(i, panel), 0, -12), local))
            {
                return _sliders[i].Group;
            }
        }
        return null;
    }

    private ClassicMenuLayout ArrangeRows(double? embeddedHeight)
    {
        bool embedded = embeddedHeight.HasValue;
        double pitch = embeddedHeight ?? 47;
        double left = embedded ? _sliders.Max(s => s.EmbeddedLabelImage.Size.Width) + 15 : 138;
        double width = embedded ? _embeddedSliderWidth : 220;
        string title = _strings.SoundOptionsTitle();
        var layout = new ClassicMenuLayout("sound", title, embedded ? left + width : 440, embedded ? pitch * _sliders.Count : 330);
        if (!embedded)
        {
            layout.Place(Label("heading", title, 12, "center", "top"),
                new((layout.Size.Width - _title.Size.Width) / 2, 22, _title.Size.Width, _title.Size.Height));
            var close = ClassicUi.DialogButtonSize(_buttonLabel.Size.Width, _button.Size.Height);
            layout.Action("ok", _closeLabel, (layout.Size.Width - close.Width) / 2, layout.Size.Height - 49, close);
        }
        for (int i = 0; i < _sliders.Count; i++)
        {
            var slider = _sliders[i];
            var label = (embedded ? slider.EmbeddedLabelImage : slider.LabelImage).Size;
            double y = i * pitch;
            double middle = y + (embedded ? (_embeddedFont.LineHeight - 14) / 2 + 7 : 92);
            layout.Place(Label(slider.LabelId, slider.Label, embedded ? 9 : 10),
                new(embedded ? 0 : 28, embedded ? y : middle - label.Height / 2, label.Width, label.Height));
            layout.Place(SimsNative.Plugins.PlumbobUI.Slider(slider.Id, 0, 10), new(left, middle - 9, width, 18));
            if (!embedded)
                layout.Place(Label(slider.ValueId, "", 10, binding: slider.ValueId),
                    new(left + width + 10, middle - 10, 60, 20));
        }
        return layout;
    }

    private CGRect PanelRect(CGSize canvas)
    {
        var size = ActiveLayout.Size;
        return EmbeddedRows is { } rows
            ? new CGRect(new CGPoint(rows.Origin.X, canvas.Height - 150 + rows.Origin.Y), size)
            : new CGRect((canvas.Width - size.Width) / 2, (canvas.Height - size.Height) / 2, size.Width, size.Height);
    }

    private CGRect LabelRect(int index, CGRect panel) => ActiveLayout.At(_sliders[index].LabelId, panel);
    private CGRect TrackRect(int index, CGRect panel) => ActiveLayout.At(_sliders[index].Id, panel).InsetBy(0, 2);
    private CGRect CloseRect(CGSize canvas)
    {
        var rect = Layout.At("ok", PanelRect(canvas));
        return rect with { X = Math.Floor(rect.X) };
    }

    private static CGRect Union(CGRect a, CGRect b)
    {
        var minX = Math.Min(a.MinX, b.MinX);
        var minY = Math.Min(a.MinY, b.MinY);
        var maxX = Math.Max(a.MaxX, b.MaxX);
        var maxY = Math.Max(a.MaxY, b.MaxY);
        return new CGRect(minX, minY, maxX - minX, maxY - minY);
    }

    private static CGRect Inset(CGRect r, double dx, double dy) =>
        new(r.X + dx, r.Y + dy, r.Width - dx * 2, r.Height - dy * 2);

    private static bool Contains(CGRect rect, CGPoint point) =>
        point.X >= rect.X && point.X < rect.X + rect.Width &&
        point.Y >= rect.Y && point.Y < rect.Y + rect.Height;
}
