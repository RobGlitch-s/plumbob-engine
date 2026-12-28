using SimsNative.Plugins;
using System.Numerics;
using DrawItem = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

public sealed partial class OriginalPluginPanelOverlay
{
    public abstract record Hit
    {
        private protected Hit() { }

        public sealed record Action(string Value) : Hit;
        public sealed record Close : Hit
        {
            public static readonly Close Instance = new();
        }
        public sealed record Inside : Hit
        {
            public static readonly Inside Instance = new();
        }
    }

    private (byte R, byte G, byte B) TitleTextColor => Description.AutoLayout ? NormalTextColor : SimsVectorUiKit.TextTitle;
    private static readonly (byte R, byte G, byte B) NormalTextColor = SimsVectorUiKit.TextNormal;
    private static readonly (byte R, byte G, byte B) HoverTextColor = SimsVectorUiKit.TextHover;

    private readonly SimsBitmapFont _font;
    private readonly ClassicUi.Captions _captions;
    private ClassicPanelLayout? _layout;
    private int Height => _layout?.Height ?? Description.Frame.Height;
    private readonly UIDevice _device;
    private readonly OriginalGameplayOverlay.Image? _panelFrame;
    private readonly OriginalGameplayOverlay.Image? _buttonSheet;
    private readonly SimsVectorUiKit.CreationButton? _creationButton;
    private readonly OriginalGameplayOverlay.Image? _closeBox;
    private readonly Dictionary<string, OriginalGameplayOverlay.Image> _recesses = new(StringComparer.Ordinal);
    private readonly Dictionary<string, OriginalGameplayOverlay.Image> _sharpIcons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (int Value, OriginalGameplayOverlay.Image Image)> _needs = new(StringComparer.Ordinal);
    private readonly OriginalGameplayOverlay.Image? _hudTiles;
    private readonly ClassicControlPanel? _controlPanel;
    private readonly ClassicPanelBack? _controlBack;
    internal bool Docked { get; set; }
    internal string? Pressed { get; set; }
    private int ButtonState(string id) => ClassicUi.ButtonState(Hovered == id, Hovered == id && Pressed == id);
    internal int HudOffset { get; set; }
    internal string CloseLabel => Description.Hud || Description.FullScreen || Description.Plain ? $"Close {_titleText}" : _closeLabel;
    private readonly OriginalGameplayOverlay.Image _meter;
    private readonly SimsVectorUiKit.PersonalityMeters? _personality;
    private readonly OriginalGameplayOverlay.Image _sliderOn;
    private OriginalGameplayOverlay.Image _title;
    private string _titleText;
    private readonly string _closeLabel;
    private readonly OriginalGameplayOverlay.Image _close;
    private readonly OriginalGameplayOverlay.Image _closeHover;
    private readonly Dictionary<string, OriginalGameplayOverlay.Image> _images = new(StringComparer.Ordinal);
    private readonly Dictionary<string, OriginalGameplayOverlay.Image[]> _textCache = new(StringComparer.Ordinal);
    private readonly LruCache<(string, int, bool), OriginalGameplayOverlay.Image> _buttonLabelCache = new(128);
    private readonly Dictionary<string, OriginalGameplayOverlay.Image?> _portraits = new(StringComparer.Ordinal);
    private readonly Func<string, OriginalGameplayOverlay.Image?>? _loadSessionImage;
    private readonly OriginalGameplayOverlay.Image _rule;
    private readonly OriginalGameplayOverlay.Image? _portraitStrip;
    private readonly OriginalGameplayOverlay.Image? _familyStrip;
    private readonly ClassicUi? _familyUi;
    private readonly ClassicUi? _inventoryUi;
    private readonly Dictionary<PluginItemIcon, OriginalGameplayOverlay.Image>? _inventoryIcons;
    private readonly OriginalGameplayOverlay.Image[]? _inventoryArrows;
    private readonly SimsVectorUiKit.CreationWells? _wells;
    private Dictionary<string, string> _values = new(StringComparer.Ordinal);

    public string PackId { get; }
    public PanelDescription Description { get; }
    public SimsBitmapFont TitleFont { get; }
    public SimsBitmapFont ButtonFont { get; }
    public IReadOnlyDictionary<string, string> Values => _values;
    public string? Hovered { get; private set; }
    public int? AnchorId { get; }
    public CGRect? Anchor { get; set; }
    public double? LotHeight { get; set; }

    public OriginalPluginPanelOverlay(
        string packId,
        PanelDescription description,
        GameContent content,
        SimsBitmapFont font,
        UIDevice device,
        string closeLabel,
        int? anchorId = null,
        Func<string, OriginalGameplayOverlay.Image?>? loadSessionImage = null)
    {
        ArgumentNullException.ThrowIfNull(packId);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(closeLabel);

        description.Validate();
        PackId = packId;
        AnchorId = anchorId;
        Description = description;
        _font = description.Hud ? TryLoadFont(content, "UIGraphics/Fonts/variablesans_08.ffn") ?? font
            : description.AutoLayout ? TryLoadFont(content, ClassicPanelLayout.BodyFont) ?? font : font;
        _ui = new ClassicUi(device, _font);
        _captions = new(content, device, _font);
        if (description.Elements.Any(e => e.Kind == PanelDescription.Kind.CreationButton))
            _creationButton = new(content, device);
        _input = new(_font, device);
        if (description.Elements.Any(e => e.Resource == "plumbob:search"))
        {
            var searchFont = TryLoadFont(content, "UIGraphics/Fonts/variablesans_08.ffn") ?? _font;
            _searchInput = new(searchFont, device);
            _searchUi = new(device, searchFont);
        }
        if (description.Elements.Any(e => e.Kind == PanelDescription.Kind.NameField))
        {
            var nameFont = TryLoadFont(content, "UIGraphics/Fonts/variablesans_10.ffn") ?? font;
            _nameInput = new(nameFont, device);
            _nameUi = new(device, nameFont);
        }
        var loadedButtonFont = description.AutoLayout ? _font : TryLoadFont(content, ClassicPanelLayout.TitleFont) ?? font;
        var loadedTitleFont = TryLoadFont(content, description.AutoLayout
            ? ClassicPanelLayout.TitleFont : "UIGraphics/Fonts/variablesans_14.ffn") ?? loadedButtonFont;
        ButtonFont = loadedButtonFont;
        TitleFont = loadedTitleFont;
        _device = device;
        _closeLabel = closeLabel;
        _loadSessionImage = loadSessionImage;

        OriginalGameplayOverlay.Image Upload(string path, bool transparent = false)
        {
            var bitmap = new SimsBitmap(content.Read(path));
            return OriginalGameplayOverlay.CreateImage(device, bitmap.Width, bitmap.Height, bitmap.Rgba, magenta: transparent);
        }

        if (description.Elements.Any(e => e.Kind is PanelDescription.Kind.Dropdown or PanelDescription.Kind.Select))
            _scrollbar = new(new SimsBitmap(content.Read(ClassicScrollbar.Resource)));
        if (description.Elements.Any(e => e.Kind == PanelDescription.Kind.Dropdown))
            _menuTiles = Upload(ClassicUi.PopupResource);
        if (_nameInput != null || description.Elements.Any(e => e.Kind is PanelDescription.Kind.Well or PanelDescription.Kind.PreviewWell))
            _wells = new(content);
        if (description.Elements.Any(e => e.Kind == PanelDescription.Kind.Inventory))
        {
            _inventoryUi = new(device, TryLoadFont(content, "UIGraphics/Fonts/variablesans_07.ffn") ?? font);
            _inventoryArrows = ClassicUi.ScrollArrows(path => Upload("UIGraphics/CPanel/" + path, true));
            _inventoryIcons = [];
            var icons = description.Elements.Where(e => e.Kind == PanelDescription.Kind.Inventory)
                .SelectMany(e => e.Options!).Select(o => o.Icon!).Distinct();
            foreach (var group in icons.GroupBy(icon => (icon.Expansion, icon.File)))
            {
                var file = content.ReadDialogObject(group.Key.Expansion, group.Key.File);
                foreach (var icon in group)
                {
                    var chunk = file.Find(SimsEngine.Formats.ResourceType.Bmp, icon.Bitmap)
                        ?? throw new ContentError($"Missing catalog bitmap {icon.Bitmap} in {icon.File}");
                    var bitmap = new SimsBitmap(chunk.Data.ToArray());
                    if (bitmap.Width != 74 || bitmap.Height != 37)
                        throw new ContentError($"Expected a 74 × 37 catalog bitmap in {icon.File}");
                    _inventoryIcons[icon] = OriginalGameplayOverlay.CreateImage(device, bitmap.Width, bitmap.Height,
                        bitmap.Rgba, magenta: true);
                }
            }
        }
        if (description.Elements.Any(e => e.Kind == PanelDescription.Kind.FamilyList))
            _familyScrollbar = new(new SimsBitmap(content.Read(ClassicScrollbar.PickerResource)), picker: true);
        if (_familyScrollbar != null || description.Elements.Any(e => e.Kind == PanelDescription.Kind.FamilyRow))
        {
            _familyStrip = Upload("UIGraphics/Nbhd/FamilyPickItemBkg.bmp");
            _familyUi = new(device, TryLoadFont(content, ClassicPanelLayout.TitleFont) ?? font);
        }
        if (_familyStrip != null || description.Elements.Any(e => e.Kind == PanelDescription.Kind.FramedPortrait))
            _portraitStrip = Upload("UIGraphics/cpanel/People/PeopleTemplate.bmp", true);
        if (description.Elements.Any(e => e.Kind == PanelDescription.Kind.Radio))
            _radioStrip = Upload("UIGraphics/CPanel/Buttons/OptRadio.bmp", true);
        if (description.Hud || description.FullScreen || description.Plain)
            _closeBox = Upload("UIGraphics/Shared/Sys/CloseBox.bmp", transparent: true);
        if (description.PanelMode is { } mode)
        {
            _controlPanel = new(content, device, Enum.Parse<SimsVectorUiKit.ModePatchKind>(mode, true));
            _controlBack = new(content);
        }
        else if (description.Hud || description.Plain) _hudTiles = Upload(ClassicUi.PopupResource);
        if (description.Window is not null && (!description.Hud || description.Elements.Any(e => e.Kind == PanelDescription.Kind.Button)))
            _buttonSheet = Upload(ClassicUi.DialogButtonResource, transparent: true);
        _rule = description.AutoLayout && description.Elements.Any(e => e.Kind == PanelDescription.Kind.Rule)
            ? Upload("UIGraphics/CPanel/Backgrounds/OptionsToothpkHoriz.bmp")
            : OriginalGameplayOverlay.CreateImage(device, 1, 1, [NormalTextColor.R, NormalTextColor.G, NormalTextColor.B, 255]);
        if (!description.AutoLayout)
            _panelFrame = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderPopupInfoFrame(
                description.Frame.Width, description.Frame.Height, SimsVectorUiKit.CurrentScale()));
        if (description.Elements.Any(e => e.Kind is PanelDescription.Kind.Personality or PanelDescription.Kind.PointPool))
            _personality = SimsVectorUiKit.PersonalityMeters.For(content);
        _meter = Upload("UIGraphics/cpanel/Buttons/optslideroff.bmp", transparent: true);
        _sliderOn = description.Elements.Any(e => e.Kind == PanelDescription.Kind.Slider)
            ? Upload("UIGraphics/cpanel/Buttons/optslideron.bmp", transparent: true) : _meter;
        if (description.Window is not null) _layout = new(description, _font, _values);
        _titleText = DisplayTitle();
        _title = OriginalGameplayOverlay.Text(_titleText, loadedTitleFont, device, TitleTextColor);
        _close = OriginalGameplayOverlay.Text(UiText.T(closeLabel), loadedButtonFont, device, NormalTextColor);
        _closeHover = OriginalGameplayOverlay.Text(UiText.T(closeLabel), loadedButtonFont, device, HoverTextColor);

        foreach (var element in description.Elements)
        {
            if (element.Kind is not (PanelDescription.Kind.Image or PanelDescription.Kind.Icon) || element.Resource is not { } resource)
            {
                continue;
            }

            if (element.Shape is { } shape)
            {
                if (element.Deboss != false && !PluginSelectorFrame.IsPicker(shape) && !PluginSelectorFrame.IsFilter(shape))
                    _recesses[element.Id] = SimsVectorUiKit.SelectorDeboss(shape);
                _images[element.Id] = SimsVectorUiKit.SelectorStrip(content, device, shape, element.Glyph, false, element.Deboss != false);
                _sharpIcons[element.Id] = SimsVectorUiKit.SelectorStrip(content, device, shape, element.Glyph, true, element.Deboss != false);
                continue;
            }

            if (element.Direction is { } direction)
            {
                _images[element.Id] = SimsVectorUiKit.AppearanceArrow(content, device, direction, false);
                _sharpIcons[element.Id] = SimsVectorUiKit.AppearanceArrow(content, device, direction, true);
                continue;
            }

            OriginalGameplayOverlay.Image? generated = resource switch
            {
                "plumbob:foundation" => ClassicControlPanel.Foundation(),
                "plumbob:recolour" => RecolourOverlay.Button(),
                "plumbob:eyedropper" => EyedropperOverlay.Button(),
                "plumbob:toolbar" => CatalogSearchOverlay.Toolbar(),
                _ => null
            };
            if (generated is { } art)
            {
                _images[element.Id] = art;
                continue;
            }

            var data = content.Read(resource);
            int width;
            int height;
            byte[] rgba;
            if (resource.EndsWith(".tga", StringComparison.OrdinalIgnoreCase))
            {
                var image = new SimsTarga(data);
                width = image.Width;
                height = image.Height;
                rgba = image.Rgba;
            }
            else
            {
                var image = new SimsBitmap(data);
                width = image.Width;
                height = image.Height;
                rgba = image.Rgba;
            }

            if (element.Kind == PanelDescription.Kind.Icon)
            {
                if (width % 4 != 0) throw new ContentError($"Expected a four-frame icon for {element.Id}");
                if (ClassicControlPanel.SharpStrip(resource, width / 4, height) is { } rendered)
                    _sharpIcons[element.Id] = SimsVectorUiKit.ToOverlayImage(rendered);
            }
            else if (LotScene.ResourceKey(resource) == "uigraphics/cpanel/backgrounds/livegadget.bmp")
                _sharpIcons[element.Id] = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderLiveGadget());
            _images[element.Id] = OriginalGameplayOverlay.CreateImage(device, width, height, rgba, magenta: true);
            if (element.Deboss == true)
                _recesses[element.Id] = SimsVectorUiKit.ImageDeboss(_images[element.Id],
                    element.Kind == PanelDescription.Kind.Icon ? 4 : 1, element.Frame.Width, element.Frame.Height);
        }
    }

    private string DisplayTitle()
    {
        string title = Description.DisplayTitle(_values);
        return Description.Window is null ? title : ClassicUi.FitLine(TitleFont, title,
            Description.Frame.Width - 2 * PlumbobUI.Padding);
    }

    public void Update(IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (DictionariesEqual(_values, values))
        {
            return;
        }

        if (_layout is not null && Description.Elements.Any(e =>
            e.Kind is PanelDescription.Kind.Label or PanelDescription.Kind.Button &&
            e.Binding is not null && Description.DisplayText(e, values) != Description.DisplayText(e, _values)))
        {
            _layout = new(Description, _font, values);
            Hovered = null;
        }
        var previous = _values;
        _values = new Dictionary<string, string>(values, StringComparer.Ordinal);
        foreach (var item in Description.Elements)
        {
            if (item.Options == null || Value(item) == previous.GetValueOrDefault(item.Binding!, "")) continue;
            int index = Selected(item);
            if (index < 0) _scrollOffsets.Remove(item.Id);
            else if (_scrollOffsets.ContainsKey(item.Id)) Reveal(item, index);
            if (_choiceFocus == item && _dropdown == null) _cursor = Math.Max(0, index);
        }
        _shownShift = null;
        var title = DisplayTitle();
        if (title != _titleText)
        {
            _titleText = title;
            _title = OriginalGameplayOverlay.Text(title, TitleFont, _device, TitleTextColor);
        }
    }

    private (double X, double Y)? _shownShift;

    private (double X, double Y) ShownShift()
    {
        if (_shownShift is { } known) return known;
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var element in Description.Elements)
        {
            bool shown = element.Kind is PanelDescription.Kind.Portrait or PanelDescription.Kind.FramedPortrait
                ? PanelDescription.PortraitReference(element, _values) is not null
                : PanelDescription.RuleVisible(element, _values);
            if (!shown) continue;
            var frame = element.Frame.CGRect;
            left = Math.Min(left, frame.X);
            top = Math.Min(top, frame.Y);
            right = Math.Max(right, frame.X + frame.Width);
            bottom = Math.Max(bottom, frame.Y + frame.Height);
        }
        var area = Description.ContentArea.CGRect;
        var shift = left > right
            ? (0.0, 0.0)
            : (Math.Round(area.X + area.Width / 2.0 - (left + right) / 2.0), Math.Round(area.Y + area.Height / 2.0 - (top + bottom) / 2.0));
        _shownShift = shift;
        return shift;
    }

    public CGRect PanelRect(CGSize canvas)
    {
        var point = Origin(canvas);
        return new CGRect(point.X, point.Y, Description.Frame.Width, Height);
    }

    private OriginalGameplayOverlay.Image IconStrip(PanelDescription.Element element) =>
        SimsBitmapFont.SharpTextEnabled && _sharpIcons.TryGetValue(element.Id, out var sharp) ? sharp : _images[element.Id];

    private static bool UsesPress(PanelDescription.Element element) =>
        element.Kind == PanelDescription.Kind.Icon && element.Binding != null ||
        element.Size.HasValue || element.Shape != null || element.Direction != null || element.Kind == PanelDescription.Kind.CreationButton;

    private int IconState(PanelDescription.Element element)
    {
        if (element.Kind == PanelDescription.Kind.FramedPortrait)
        {
            var state = _values.GetValueOrDefault(element.Binding + ".state");
            return ClassicUi.PortraitState(state == "selected", element.Action != null && Hovered == element.Id, state == "disabled");
        }
        if (UsesPress(element) && element.Binding is { } key && _values.TryGetValue(key, out string? value))
        {
            if (value == "disabled") return 3;
            if (element.Kind == PanelDescription.Kind.Icon && element.Shape == null && value == "selected") return 1;
            if (element.Shape != null && !PluginSelectorFrame.IsPicker(element.Shape) && value == element.Id) return 1;
        }
        return ButtonState(element.Id);
    }

    private bool ElementContains(PanelDescription.Element element, CGSize canvas, CGPoint point)
    {
        var area = ElementRect(element, canvas);
        if (element.Kind == PanelDescription.Kind.CreationButton) return _creationButton!.Contains(area, point);
        if (PluginSelectorFrame.IsPicker(element.Shape))
            return SimsVectorUiKit.SelectorContains(_sharpIcons[element.Id], area, point);
        return element.Shape == null ? Contains(area, point)
            : SimsVectorUiKit.SelectorContains(IconStrip(element), area, point);
    }

    internal bool BeginSelectorPress(CGPoint point, CGSize canvas, double scale)
    {
        if (_dropdown != null || !Description.Elements.Any(UsesPress)) return false;
        Hover(point, canvas, scale);
        var selector = Description.Elements.FirstOrDefault(e => UsesPress(e) && e.Id == Hovered);
        if (selector == null || IconState(selector) == 3) return false;
        Pressed = selector.Id;
        return true;
    }

    private PanelDescription.Element? ControlAt(CGPoint point, CGSize canvas)
    {
        if (Contains(CloseRect(canvas), point)) return null;
        for (int i = Description.Elements.Count - 1; i >= 0; i--)
        {
            var element = Description.Elements[i];
            if (!ElementContains(element, canvas, point)) continue;
            if (element.Kind is PanelDescription.Kind.Portrait or PanelDescription.Kind.FramedPortrait)
            {
                if (PortraitImage(element) != null) return element;
                continue;
            }
            if (element.Kind is PanelDescription.Kind.Button or PanelDescription.Kind.FamilyRow or PanelDescription.Kind.CreationButton
                or PanelDescription.Kind.Icon or PanelDescription.Kind.Input or PanelDescription.Kind.NameField
                or PanelDescription.Kind.Checkbox or PanelDescription.Kind.Slider ||
                element.Action != null || element.Options != null || element.Tooltip != null || _layout?.Overflow(element.Id) != null)
                return element;
        }
        return null;
    }

    public Hit? HitTest(CGPoint point, CGSize canvas, double scale)
    {
        var logical = new CGSize(canvas.Width / scale, canvas.Height / scale);
        var local = new CGPoint(point.X / scale, point.Y / scale);
        if (Contains(CloseRect(logical), local))
        {
            return Hit.Close.Instance;
        }

        if (ControlAt(local, logical) is { Action: { } action } element && IconState(element) != 3 &&
            element.Kind is PanelDescription.Kind.Button or PanelDescription.Kind.FamilyRow or PanelDescription.Kind.CreationButton
                or PanelDescription.Kind.Icon or PanelDescription.Kind.Portrait or PanelDescription.Kind.FramedPortrait)
            return new Hit.Action(action);

        return Contains(PanelRect(logical), local) ? Hit.Inside.Instance : null;
    }

    internal void ClearHover()
    {
        Editor.CancelDrag();
        Hovered = null;
        _choicePointer = null;
    }

    public void Hover(CGPoint point, CGSize canvas, double scale)
    {
        var logical = new CGSize(canvas.Width / scale, canvas.Height / scale);
        var local = new CGPoint(point.X / scale, point.Y / scale);
        if (_choicePointer != local) _keyboard = false;
        _choicePointer = local;
        if (_dropdown is not null)
        {
            Hovered = _dropdown.Id;
            return;
        }
        if (Contains(CloseRect(logical), local))
        {
            Hovered = "close";
            return;
        }

        Hovered = ControlAt(local, logical)?.Id;
    }

    public (string Text, CGRect Rect)? Tooltip(CGSize canvas)
    {
        if (ChoiceTooltip(canvas) is { } tipTextAndRect) return tipTextAndRect;
        if (_dropdown != null) return null;
        if (_closeBox != null && Hovered == "close") return (CloseLabel, CloseRect(canvas));
        foreach (var element in Description.Elements)
        {
            if (element.Kind == PanelDescription.Kind.FramedPortrait && element.Id == Hovered && PortraitImage(element) == null) continue;
            if (element.Id == Hovered && element.Members is { } members && _choicePointer is { } pointer)
            {
                if (MemberTip(members, ElementRect(element, canvas), pointer) is { } memberTip) return memberTip;
            }
            if (element.Id == Hovered && (element.Tooltip ?? _layout?.Overflow(element.Id)) is { Length: > 0 } tipText)
                return (tipText, ElementRect(element, canvas));
            if (element.Kind is not (PanelDescription.Kind.Portrait or PanelDescription.Kind.FramedPortrait)
                || !string.Equals(Hovered, element.Id, StringComparison.Ordinal)
                || !_values.TryGetValue(element.Binding + PanelDescription.PortraitTipSuffix, out string? tip)
                || tip.Length == 0)
                continue;
            return (tip, ElementRect(element, canvas));
        }

        return null;
    }

    private OriginalGameplayOverlay.Image? PortraitImage(PanelDescription.Element element)
    {
        return PanelDescription.PortraitReference(element, _values) is { } reference ? PortraitImage(reference.File) : null;
    }

    private OriginalGameplayOverlay.Image? PortraitImage(string file)
    {
        if (_portraits.TryGetValue(file, out var cached))
            return cached;
        if (_portraits.Count > 128) _portraits.Clear();
        return _portraits[file] = _loadSessionImage?.Invoke(file);
    }

    public IReadOnlyList<(string Label, CGRect Rect)> Controls(CGSize canvas)
    {
        var result = new List<(string Label, CGRect Rect)>();
        if (_dropdown is { } open)
            return ChoiceTargets(open, canvas).Select(t => (t.Text, t.Rect)).ToList();
        foreach (var element in Description.Elements)
        {
            var text = element.AccessibilityLabel ?? Description.DisplayText(element, _values);
            switch (element.Kind)
            {
                case PanelDescription.Kind.Radio:
                case PanelDescription.Kind.Inventory:
                case PanelDescription.Kind.FamilyList:
                case PanelDescription.Kind.Select:
                case PanelDescription.Kind.Dropdown:
                    result.AddRange(ChoiceTargets(element, canvas).Select(t => (t.Text, t.Rect)));
                    break;
                case PanelDescription.Kind.NameField:
                case PanelDescription.Kind.Input:
                case PanelDescription.Kind.Checkbox:
                case PanelDescription.Kind.Slider:
                    result.Add((element.AccessibilityLabel ?? element.Text ?? element.Id, ElementRect(element, canvas)));
                    break;
                case PanelDescription.Kind.Icon:
                case PanelDescription.Kind.FamilyRow:
                case PanelDescription.Kind.CreationButton:
                case PanelDescription.Kind.Button:
                    result.Add((text, ElementRect(element, canvas)));
                    break;
                case PanelDescription.Kind.Personality:
                case PanelDescription.Kind.PointPool:
                    result.Add(($"{element.AccessibilityLabel ?? element.Id} {PanelDescription.Points(element, _values)}", ElementRect(element, canvas)));
                    break;
                case PanelDescription.Kind.Need:
                case PanelDescription.Kind.Meter:
                {
                    var fractionText = Description.MeterFraction(element, _values) is { } fraction
                        ? $"{(int)Math.Round(fraction * 100.0, MidpointRounding.AwayFromZero)}%"
                        : string.Empty;
                    result.Add(($"{element.AccessibilityLabel ?? element.Id} {fractionText}", ElementRect(element, canvas)));
                    break;
                }
                case PanelDescription.Kind.Label:
                case PanelDescription.Kind.List:
                case PanelDescription.Kind.Image:
                    if (!string.IsNullOrEmpty(text))
                    {
                        result.Add((text, ElementRect(element, canvas)));
                    }
                    break;
                case PanelDescription.Kind.FramedPortrait:
                case PanelDescription.Kind.Portrait:
                    if (PortraitImage(element) is not null)
                    {
                        result.Add((element.AccessibilityLabel ?? element.Id, ElementRect(element, canvas)));
                    }
                    break;
            }
        }

        result.Add((CloseLabel, CloseRect(canvas)));
        return result;
    }

    private void DrawFamilyRow(List<DrawItem> items, CGRect area, string name, string[] members, bool selected, bool hover)
    {
        float v = selected ? 2f / 3 : hover ? 1f / 3 : 0;
        var strip = ClassicUi.FamilyRowStrip(_familyStrip!.Value, (int)area.Width);
        if (strip.Size.Width == area.Width)
            items.Add(new(strip, area, new(0, v, 1, 1f / 3)));
        else
        {
            const int cap = 20;
            float u = cap / (float)strip.Size.Width;
            items.Add(new(strip, new(area.X, area.Y, cap, area.Height), new(0, v, u, 1f / 3)));
            items.Add(new(strip, new(area.X + cap, area.Y, area.Width - 2 * cap, area.Height), new(u, v, 1 - 2 * u, 1f / 3)));
            items.Add(new(strip, new(area.MaxX - cap, area.Y, cap, area.Height), new(1 - u, v, u, 1f / 3)));
        }
        var color = selected ? SimsVectorUiKit.TextSelected : hover ? HoverTextColor : NormalTextColor;
        items.Add(_familyUi!.FamilyName(name, area, color));
        var frames = ClassicUi.PortraitStrip(_portraitStrip!.Value);
        for (int i = 0; i < members.Length; i++)
        {
            var slot = OriginalFamilyPickerLayout.MemberFrameRect(new(area.X, area.Y), i);
            bool over = hover && _choicePointer is { } pointer && slot.Contains(pointer);
            items.Add(ClassicUi.Frame(frames, slot, over ? 2 : selected ? 1 : 0));
            if (PanelDescription.PortraitReference(members[i], _values) is { } reference && PortraitImage(reference.File) is { } face)
            {
                var size = new CGSize(face.Size.Width / reference.Columns, face.Size.Height / reference.Rows);
                items.Add(new(face, OriginalFamilyPickerLayout.MemberPortraitRect(slot, size),
                    new(0, 0, 1f / reference.Columns, 1f / reference.Rows)));
            }
        }
    }

    public IReadOnlyList<DrawItem> DrawItems(CGSize canvas)
    {
        var panel = PanelRect(canvas);
        var items = new List<DrawItem>();
        var whole = new Vector4(0f, 0f, 1f, 1f);

        if (Description.FullScreen)
            items.Add(new(SimsVectorUiKit.CreationWells.Background, panel, whole));
        else if (_controlPanel is { } controls)
        {
            _controlBack!.Draw(panel.Width, (float)panel.Y + 33, 1, 0, draw =>
                items.Add(new(ClassicUi.Sheet(draw.Texture), new(panel.X + draw.Rect.X, draw.Rect.Y, draw.Rect.Z, draw.Rect.W), draw.UV)));
            controls.AddBase(items, panel.MaxY, panel.X);
        }
        else if (_hudTiles is { } tiles)
        {
            if (!Docked)
                ClassicUi.DrawPopupFrame(tiles, panel, items.Add);
        }
        else if (Description.Framed ?? true)
        {
            items.Add(_panelFrame is { } frame ? new DrawItem(frame, panel, whole) : ClassicUi.Panel(panel));
            double titleY = Description.AutoLayout ? Math.Round(20 - _title.Size.Height / 2) : 14;
            items.Add(new DrawItem(
                _title,
                new CGRect(Math.Round(panel.MidX - _title.Size.Width / 2), panel.Y + titleY, _title.Size.Width, _title.Size.Height),
                whole));
        }

        if (_wells is not null)
        {
            foreach (var element in Description.Elements)
            {
                if (element.Kind is not (PanelDescription.Kind.Well or PanelDescription.Kind.PreviewWell)) continue;
                var area = ElementRect(element, canvas);
                var well = _wells.Frame(element.Id, (int)area.Width, (int)area.Height, SimsBitmapFont.SharpTextEnabled,
                    preview: element.Kind == PanelDescription.Kind.PreviewWell);
                items.Add(new(well, area, whole));
            }
        }

        if (_recesses.Count != 0)
        {
            const int pad = SimsVectorUiKit.DebossPadding;
            foreach (var element in Description.Elements)
            {
                if (!_recesses.TryGetValue(element.Id, out var recess)) continue;
                var area = ElementRect(element, canvas);
                items.Add(new(recess, new(area.X - pad, area.Y - pad, area.Width + 2 * pad, area.Height + 2 * pad), whole));
            }
        }

        foreach (var element in Description.Elements)
        {
            var area = ElementRect(element, canvas);
            if (element.LabelStyle is { } style)
            {
                string text = Description.DisplayText(element, _values);
                if (text.Length != 0) items.Add(_captions.Draw(text, area, style, NormalTextColor));
                continue;
            }
            if (_layout is not null && element.Kind is PanelDescription.Kind.Label or PanelDescription.Kind.Button or PanelDescription.Kind.Checkbox)
            {
                bool hovered = element.Id == Hovered && element.Kind != PanelDescription.Kind.Label;
                bool button = element.Kind == PanelDescription.Kind.Button;
                int state = button ? IconState(element) : 0;
                if (button)
                {
                    ClassicUi.DrawDialogButton(area, state, _buttonSheet, items.Add);
                }
                else if (element.Kind == PanelDescription.Kind.Checkbox)
                {
                    items.Add(ClassicUi.CheckBox(area, Checked(element), hovered));
                    area = new(area.X + PlumbobUI.CheckInset, area.Y, area.Width - PlumbobUI.CheckInset, area.Height);
                }
                var lines = _layout.Text(element.Id).Lines;
                double y = button
                    ? Math.Floor(area.MidY - ButtonFont.CapMidYPx - (lines.Length - 1) * _font.LineHeight / 2.0)
                    : Description.Plain && element.Kind == PanelDescription.Kind.Label ? area.Y
                    : Math.Round(area.MidY - lines.Length * _font.LineHeight / 2.0);
                foreach (string line in lines)
                {
                    if (button && ButtonLabel(line, state) is { } caption)
                    {
                        items.Add(new DrawItem(caption, new CGRect(
                            Math.Floor(area.MidX - caption.Size.Width / 2), y, caption.Size.Width, caption.Size.Height), whole));
                    }
                    else if (line.Length > 0 && area.Width > 0)
                        items.Add(_ui.Label(line, new CGRect(area.X, y, area.Width, _font.LineHeight),
                            hovered ? HoverTextColor : NormalTextColor));
                    y += _font.LineHeight;
                }
                continue;
            }
            switch (element.Kind)
            {
                case PanelDescription.Kind.Radio:
                case PanelDescription.Kind.Inventory:
                case PanelDescription.Kind.FamilyList:
                case PanelDescription.Kind.Select:
                case PanelDescription.Kind.Dropdown:
                    DrawChoices(items, element, canvas, false);
                    break;
                case PanelDescription.Kind.Label:
                {
                    var wrapped = Lines(Description.DisplayText(element, _values), (int)area.Width);
                    for (int index = 0; index < wrapped.Length; index++)
                    {
                        var line = wrapped[index];
                        double y = Description.AutoLayout && wrapped.Length == 1
                            ? Math.Round(area.MidY - line.Size.Height / 2) : area.Y + index * _font.LineHeight;
                        // Font LineHeight includes 3px padding; clip against the glyph box rather than padding.
                        if (y + _font.LineHeight > area.Y + area.Height + 3.0)
                        {
                            break;
                        }

                        items.Add(new DrawItem(
                            line,
                            new CGRect(area.X, y, Math.Min(line.Size.Width, area.Width), line.Size.Height),
                            new Vector4(0f, 0f, (float)Math.Min(1.0, area.Width / Math.Max(1.0, line.Size.Width)), 1f)));
                    }
                    break;
                }
                case PanelDescription.Kind.List:
                {
                    items.Add(new DrawItem(ClassicUi.Well((int)Math.Round(area.Width), (int)Math.Round(area.Height)), area, whole));
                    var wrapped = Lines(Description.DisplayText(element, _values), (int)area.Width - 14);
                    for (int index = 0; index < wrapped.Length; index++)
                    {
                        var line = wrapped[index];
                        double y = area.Y + 6.0 + index * _font.LineHeight;
                        if (y + _font.LineHeight > area.Y + area.Height - 4.0)
                        {
                            break;
                        }

                        items.Add(new DrawItem(
                            line,
                            new CGRect(area.X + 7.0, y, Math.Min(line.Size.Width, area.Width - 14.0), line.Size.Height),
                            new Vector4(0f, 0f, (float)Math.Min(1.0, (area.Width - 14.0) / Math.Max(1.0, line.Size.Width)), 1f)));
                    }
                    break;
                }
                case PanelDescription.Kind.FamilyRow:
                    DrawFamilyRow(items, area, element.Text!, element.Members!, Value(element) == element.Id, Hovered == element.Id);
                    break;
                case PanelDescription.Kind.CreationButton:
                {
                    var parts = _creationButton!.Draw(area, UiText.T(element.Text!), IconState(element));
                    items.Add(parts.Face);
                    items.Add(parts.Label);
                    break;
                }
                case PanelDescription.Kind.Button:
                {
                    int state = IconState(element);
                    ClassicUi.DrawDialogButton(area, state, _buttonSheet, items.Add);
                    if (ButtonLabel(Description.DisplayText(element, _values), state) is { } label)
                    {
                        items.Add(new DrawItem(
                            label,
                            new CGRect(
                                Math.Floor(area.X + area.Width / 2.0 - label.Size.Width / 2.0),
                                Math.Floor(area.Y + area.Height / 2.0 - label.Size.Height / 2.0),
                                label.Size.Width,
                                label.Size.Height),
                            whole));
                    }
                    break;
                }
                case PanelDescription.Kind.NameField:
                case PanelDescription.Kind.Input:
                {
                    if (element.Resource == "plumbob:search")
                    {
                        _searchUi!.DrawSearch(items, area, Value(element), element.Text ?? "", element == _editing ? Editor : null, _choicePointer);
                        break;
                    }
                    bool name = element.Kind == PanelDescription.Kind.NameField;
                    var background = name ? _wells!.Frame(element.Id, element.Frame.Width, element.Frame.Height,
                        SimsBitmapFont.SharpTextEnabled, name: true) : ClassicUi.Well(element.Frame.Width, element.Frame.Height);
                    items.Add(new(background, area, whole));
                    var bounds = TextBounds(element, area);
                    if (element == _editing)
                        Editor.Draw(bounds, items.Add);
                    else
                        items.Add((name ? _nameUi! : _ui).InputText(bounds, Value(element), element.Text ?? "", false));
                    break;
                }
                case PanelDescription.Kind.Checkbox:
                {
                    bool hover = element.Id == Hovered;
                    items.Add(ClassicUi.CheckBox(area, Checked(element), hover));
                    items.Add(_ui.Label(UiText.T(element.Text ?? ""), new CGRect(area.X + 19, area.Y, area.Width - 19, area.Height),
                        hover ? HoverTextColor : NormalTextColor));
                    break;
                }
                case PanelDescription.Kind.Slider:
                case PanelDescription.Kind.Meter:
                {
                    bool interactive = element.Kind == PanelDescription.Kind.Slider;
                    double? fraction = element == _slider ? _fraction : Description.MeterFraction(element, _values);
                    if (interactive) fraction ??= 0;
                    var texture = interactive && fraction > 0 ? _sliderOn : _meter;
                    double segment = SegmentWidth(area);
                    double height = Math.Min(area.Height, texture.Size.Height);
                    double y = Math.Round(area.MidY - height / 2);
                    ClassicUi.DrawSlider(texture, new(area.X, y, area.Width, height), segment, fraction, items.Add);
                    break;
                }
                case PanelDescription.Kind.Personality:
                case PanelDescription.Kind.PointPool:
                    var points = _personality!.Frame(PanelDescription.Points(element, _values),
                        element.Kind == PanelDescription.Kind.PointPool, SimsBitmapFont.SharpTextEnabled);
                    items.Add(new(points, area, whole));
                    break;
                case PanelDescription.Kind.Need:
                    if (Description.MeterFraction(element, _values) is { } amount)
                    {
                        int value = (int)Math.Round(amount * 200) - 100;
                        if (!_needs.TryGetValue(element.Id, out var bar) || bar.Value != value)
                        {
                            var colors = OriginalGameplayLayout.BarColors(value);
                            bar = (value, OriginalGameplayOverlay.CreateNeedBar(_device, OriginalGameplayLayout.BarWidth(value),
                                colors.Green, colors.Red));
                            _needs[element.Id] = bar;
                        }
                        items.Add(new(bar.Image, area, whole));
                    }
                    break;
                case PanelDescription.Kind.Icon:
                    int rows = string.Equals(element.Resource, "UIGraphics/cpanel/Buttons/pause.bmp", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
                    items.Add(new(IconStrip(element), area, ClassicUi.FrameUV(IconState(element), rows: rows)));
                    break;
                case PanelDescription.Kind.Image:
                    items.Add(new DrawItem(IconStrip(element), area, whole));
                    break;
                case PanelDescription.Kind.FramedPortrait:
                case PanelDescription.Kind.Portrait:
                    if (PortraitImage(element) is { } face
                        && PanelDescription.PortraitReference(element, _values) is { } reference)
                    {
                        if (element.Kind == PanelDescription.Kind.FramedPortrait && _portraitStrip is { } strip)
                        {
                            items.Add(ClassicUi.Frame(ClassicUi.PortraitStrip(strip), area, IconState(element)));
                            items.Add(ClassicUi.PortraitFace(face, area, reference.Columns, reference.Rows));
                            break;
                        }
                        bool lit = element.Action is not null && reference.Columns > 1
                            && string.Equals(Hovered, element.Id, StringComparison.Ordinal);
                        float frame = 1f / reference.Columns;
                        items.Add(new DrawItem(face, area, new Vector4(lit ? frame : 0f, 0f, frame, 1f / reference.Rows)));
                    }
                    break;
                case PanelDescription.Kind.Rule:
                    if (PanelDescription.RuleVisible(element, _values))
                    {
                        items.Add(new DrawItem(_rule, area, whole));
                    }
                    break;
            }
        }

        var closeArea = CloseRect(canvas);
        bool isCloseHovered = string.Equals(Hovered, "close", StringComparison.Ordinal);
        if (_closeBox is { } closeBox)
        {
            var strip = SimsBitmapFont.SharpTextEnabled
                ? SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderWindowSmallBoxStrip(true)) : closeBox;
            items.Add(ClassicUi.Frame(strip, closeArea, ButtonState("close")));
            if (_dropdown is { } menu) DrawChoices(items, menu, canvas, true);
            return items;
        }
        ClassicUi.DrawDialogButton(closeArea, isCloseHovered ? 2 : 0, _buttonSheet, items.Add);
        var activeClose = isCloseHovered ? _closeHover : _close;
        items.Add(new DrawItem(
            activeClose,
            new CGRect(
                Math.Floor(closeArea.X + closeArea.Width / 2.0 - activeClose.Size.Width / 2.0),
                Math.Floor(closeArea.MidY - (_layout is null ? activeClose.Size.Height / 2.0 : ButtonFont.CapMidYPx)),
                activeClose.Size.Width,
                activeClose.Size.Height),
            whole));
        if (_dropdown is { } open) DrawChoices(items, open, canvas, true);
        return items;
    }

    private CGPoint Origin(CGSize canvas)
    {
        if (Description.Hud)
            return OriginalHudLayout.Frame(canvas, Description.Frame.Width, Height, Docked, HudOffset).Origin;
        if (Anchor is { } anchor)
        {
            double width = Description.Frame.Width;
            double height = Height;
            const double gap = 12.0;
            double x = anchor.X + anchor.Width + gap;
            if (x + width > canvas.Width)
            {
                x = anchor.X - gap - width;
            }

            double bottom = Math.Min(canvas.Height, LotHeight ?? canvas.Height);
            double y = anchor.Y + anchor.Height / 2.0 - height / 2.0;
            return new CGPoint(
                Math.Round(Math.Max(0.0, Math.Min(x, canvas.Width - width)), MidpointRounding.AwayFromZero),
                Math.Round(Math.Max(0.0, Math.Min(y, bottom - height)), MidpointRounding.AwayFromZero));
        }

        if (Description.AutoLayout)
            return new CGPoint(Math.Max(0, Math.Round((canvas.Width - Description.Frame.Width) / 2)),
                Math.Max(0, Math.Round((canvas.Height - Height) / 2)));

        double left = (canvas.Width - PanelDescription.LogicalWidth) / 2.0;
        double top = (canvas.Height - PanelDescription.LogicalHeight) / 2.0;
        return new CGPoint(Math.Max(0.0, left) + Description.Frame.X, Math.Max(0.0, top) + Description.Frame.Y);
    }

    internal CGRect ElementRect(PanelDescription.Element element, CGSize canvas)
    {
        var point = Origin(canvas);
        var rect = (_layout?.Frame(element.Id) ?? element.Frame).CGRect;
        if (Description.CenterShown == true && element.Kind is PanelDescription.Kind.Portrait or PanelDescription.Kind.FramedPortrait or PanelDescription.Kind.Rule)
        {
            var (shiftX, shiftY) = ShownShift();
            point = new CGPoint(point.X + shiftX, point.Y + shiftY);
        }
        return new CGRect(rect.X + point.X, rect.Y + point.Y, rect.Width, rect.Height);
    }

    internal CGRect CloseRect(CGSize canvas)
    {
        var panel = PanelRect(canvas);
        if (_closeBox is not null)
            return OriginalHudLayout.CloseBox(panel, _closeBox.Value.Size);
        if (Description.AutoLayout)
        {
            if (_layout is null)
            {
                double oldWidth = Math.Max(76, Math.Ceiling(_close.Size.Width) + 24);
                return new CGRect(Math.Round(panel.MidX - oldWidth / 2), panel.MaxY - 35, oldWidth, 23);
            }
            double buttonWidth = PlumbobUI.ButtonMetrics(ButtonSize.Standard).Fit(_close.Size.Width);
            const double bottom = PlumbobUI.ButtonBottomMargin;
            return new CGRect(Math.Round(panel.MidX - buttonWidth / 2), panel.MaxY - bottom - PlumbobUI.ButtonHeight,
                buttonWidth, PlumbobUI.ButtonHeight);
        }
        double width = PlumbobUI.ButtonMetrics(ButtonSize.Standard).Fit(_close.Size.Width, 10);
        return new CGRect(Math.Floor(panel.X + panel.Width / 2.0 - width / 2.0), panel.Y + panel.Height - 41.0, width, PlumbobUI.ButtonHeight);
    }

    private OriginalGameplayOverlay.Image[] Lines(string text, int width)
    {
        string key = $"{width}\0{text}";
        if (_textCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var paragraphs = text.Split('\n', StringSplitOptions.None);
        var wrapped = new List<string>();
        foreach (var line in paragraphs)
        {
            try
            {
                wrapped.AddRange(_font.WrappedLines(line, Math.Max(8, width)));
            }
            catch
            {
                wrapped.Add(line);
            }
        }

        var rendered = new List<OriginalGameplayOverlay.Image>(wrapped.Count);
        foreach (var line in wrapped)
        {
            try
            {
                rendered.Add(OriginalGameplayOverlay.Text(line, _font, _device, NormalTextColor));
            }
            catch
            {
            }
        }

        var array = rendered.ToArray();
        if (_textCache.Count > 256)
        {
            _textCache.Clear();
        }

        _textCache[key] = array;
        return array;
    }

    private OriginalGameplayOverlay.Image? ButtonLabel(string text, int state)
    {
        var key = (text, state, SimsBitmapFont.SharpTextEnabled);
        if (_buttonLabelCache.TryGetValue(key, out var cached)) return cached;
        string line = text.Replace("\r\n", " ", StringComparison.Ordinal).Replace('\n', ' ').Replace('\r', ' ');
        var color = state switch
        {
            1 => SimsVectorUiKit.TextSelected, 2 => HoverTextColor,
            3 => SimsVectorUiKit.TextDialogDisabled, _ => NormalTextColor
        };
        try { return _buttonLabelCache[key] = OriginalGameplayOverlay.Text(line, ButtonFont, _device, color); }
        catch (ContentError) { return null; }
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

    private static bool DictionariesEqual(Dictionary<string, string> lhs, IReadOnlyDictionary<string, string> rhs)
    {
        if (lhs.Count != rhs.Count)
        {
            return false;
        }

        foreach (var (key, value) in lhs)
        {
            if (!rhs.TryGetValue(key, out var other) || !string.Equals(value, other, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Contains(CGRect rect, CGPoint point) =>
        rect.Width > 0 && rect.Height > 0 &&
        point.X >= rect.X && point.X < rect.X + rect.Width &&
        point.Y >= rect.Y && point.Y < rect.Y + rect.Height;
}
