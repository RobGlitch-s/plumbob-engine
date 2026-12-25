using System.Globalization;
using DrawItem = SimsSDL.UI.OriginalGameplayOverlay.Part;
using SimsSDL;
using SimsNative.Plugins;
using static SimsSDL.UI.HouseholdCreationLayout;
using CreationWells = SimsSDL.UI.SimsVectorUiKit.CreationWells;
using PersonalityMeters = SimsSDL.UI.SimsVectorUiKit.PersonalityMeters;

namespace SimsSDL.UI;

public sealed class OriginalHouseholdCreationOverlay
{
    private sealed class Draft
    {
        public string Name = "";
        public string Bio = "";
        public bool Female;
        public string Age = "adult";
        public bool Child => Age == "child";
        public string Skin = "med";
        public string BodyType = "fit";
        public int HeadIndex;
        public int BodyIndex;
        public string? HeadChoice;
        public string? BodyChoice;
        public HouseholdAppearanceSelectionCache AppearanceSelections = new();
        public int[] Personality = [0, 0, 0, 0, 0];
        public int? Zodiac;

        public string Code => (Female ? "f" : "m") + (Child ? "c" : "a") + BodyType;

        public HouseholdCreationRequest.Member ToMember() =>
            new(Name, Bio, Code, Skin, Personality, HeadChoice, BodyChoice, Zodiac, Age == "elder" ? Age : null);

        public Draft Clone()
        {
            var selections = new HouseholdAppearanceSelectionCache();
            foreach (string gender in new[] { "m", "f" })
            {
                foreach (string age in new[] { "adult", "child", "elder" })
                {
                    if (AppearanceSelections.Selection(gender, age) is { } indices)
                    {
                        selections.Remember(indices, gender, age);
                    }
                }
            }

            return new Draft
            {
                Name = Name,
                Bio = Bio,
                Female = Female,
                Age = Age,
                Skin = Skin,
                BodyType = BodyType,
                HeadIndex = HeadIndex,
                BodyIndex = BodyIndex,
                HeadChoice = HeadChoice,
                BodyChoice = BodyChoice,
                AppearanceSelections = selections,
                Personality = [.. Personality],
                Zodiac = Zodiac,
            };
        }
    }

    private enum Page { Family, Sim }
    private enum Field { Family, Sim, Bio }

    private static readonly (byte R, byte G, byte B) DefaultTextColor = (195, 205, 205);
    private static readonly (byte R, byte G, byte B) HoverTextColor = (255, 255, 255);
    private static readonly (byte R, byte G, byte B) SelectedTextColor = (0, 255, 255);
    private static readonly (byte R, byte G, byte B) ErrorTextColor = (255, 150, 132);

    private static readonly PluginLabelStyle BioLine = new(10, Vertical: "top");

    private readonly string? _elderLabel;
    private bool AllowElder => _elderLabel != null;
    private HouseholdCreationLayout SimLayout => AllowElder ? SimWithElder : Sim;
    private HouseholdCreationLayout Layout => _page == Page.Family ? Family : SimLayout;
    private static string[] TraitKeys => Traits;

    private static string FamilyControl(string key) => key switch
    {
        "addPerson" => "addSim",
        "deletePerson" => "deleteSim",
        "editPerson" => "editSim",
        _ => throw new ArgumentOutOfRangeException(nameof(key))
    };

    private readonly SingleLineEditor _nameEditor;
    private CGRect NameRect => Layout["name"];
    private static CGRect BioRect => Sim["biography"];
    private static CGRect ZodiacRect => Sim["zodiac"];
    private static CGRect FigureRect
    {
        get
        {
            var stage = Sim["preview"];
            return new(stage.X + 59, stage.Y + 45, stage.Width - 112, stage.Height - 75);
        }
    }

    private readonly UIDevice _device;
    private readonly SimsBitmapFont _font;
    private readonly ClassicUi.Captions _captions;
    private readonly PluginLabelStyle? _localizedTrait;
    private readonly SimsBitmapFont _tooltipFont;
    private readonly OriginalGameplayOverlay.Image _outerFill;
    private readonly OriginalGameplayOverlay.Image _familyBackground;
    private readonly List<DrawItem> _familyRecesses = [];
    private readonly OriginalGameplayOverlay.Image _simBackground;
    private readonly List<DrawItem> _selectorRecesses = [];
    private readonly List<DrawItem> _ageRecesses = [];
    private readonly OriginalUIStrings _strings;
    private readonly Dictionary<string, OriginalGameplayOverlay.Image> _sharpButtons = new(StringComparer.Ordinal);
    private readonly PersonalityMeters _meters;
    private readonly Dictionary<string, OriginalGameplayOverlay.Image> _buttonSheets = new(StringComparer.Ordinal);
    private readonly SimsVectorUiKit.CreationButton _tileButton;
    private readonly List<Draft> _members = [];
    private readonly Dictionary<string, OriginalGameplayOverlay.Image> _rolloverTipCache = new(StringComparer.Ordinal);

    private Page _page = Page.Family;
    private Field _field = Field.Family;
    private string _familyName = "";
    private Draft _draft = new();
    private HouseholdAppearanceCatalog? _appearanceCatalog;
    private int? _editingMember;
    private int _selectedMember = -1;
    private int _caretOffset;
    private string _error = "";
    private string? _rolloverTipText;
    private CGPoint _rolloverTipAnchor = CGPoint.Zero;
    private double? _rolloverTipStartedAt;
    private bool _rolloverTipQuickTips = true;
    private string? _hoveredControl;
    private string? _pressedControl;
    private bool _quickTips = true;

    public bool Submitting { get; private set; }

    public Action<HouseholdCreationRequest.Member>? SaveExisting { get; set; }
    private int _originalHead;
    private int _originalBody;
    private string? _originalSkin;

    public void EditExisting(IReadOnlyDictionary<string, JsonElement> data)
    {
        _page = Page.Sim;
        _originalSkin = data["skin"].GetString()!;
        _originalHead = data["headIndex"].GetInt32();
        _originalBody = data["bodyIndex"].GetInt32();
        int sign = data["zodiac"].GetInt32();
        _draft = new Draft
        {
            Name = data["name"].GetString()!, Bio = data["bio"].GetString()!,
            Female = data["gender"].GetString() == "f", Age = data["age"].GetString()!,
            Skin = _originalSkin, HeadIndex = Math.Max(0, _originalHead), BodyIndex = Math.Max(0, _originalBody),
            Personality = data["personality"].EnumerateArray().Select(v => v.GetInt32()).ToArray(),
            Zodiac = sign is >= 1 and <= 12 ? sign : null
        };
        FocusName();
    }

    public void BeginSubmission() => Submitting = true;

    public Action<string>? PlaySound { get; set; }

    public Action<System.Action>? ConfirmUnspent { get; set; }

    public System.Action? ClearPreview { get; set; }

    public OriginalHouseholdCreationOverlay(GameContent content, UIDevice device, string? elderLabel = null)
    {
        ArgumentNullException.ThrowIfNull(content);

        _elderLabel = elderLabel;
        _device = device;
        _strings = new OriginalUIStrings(content);
        SimsBitmapFont loaded10 = new(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));
        SimsBitmapFont loaded8 = TryLoadFont(content, "UIGraphics/Fonts/variablesans_08.ffn") ?? loaded10;
        SimsBitmapFont loaded9 = TryLoadFont(content, "UIGraphics/Fonts/variablesans_09.ffn") ?? loaded8;
        SimsBitmapFont loaded12 = TryLoadFont(content, "UIGraphics/Fonts/variablesans_12.ffn") ?? loaded10;
        SimsBitmapFont loadedTooltip = TryLoadFont(content, "UIGraphics/Fonts/variablesans_07.ffn") ?? loaded9;
        _font = loaded10;
        _nameEditor = new(_font, device);
        FocusName();
        _tooltipFont = loadedTooltip;
        _captions = new(content, device, _font);
        if (content.Language.Code is 3 or 4) _localizedTrait = new(12, "right");
        _outerFill = Upload(device, 1, 1, [0, 50, 0, 255]);

        SimsBitmap family = new(content.Read("UIGraphics/Nbhd/DsgnFamBkg.bmp"));
        SimsBitmap sim = new(content.Read("UIGraphics/Nbhd/CreateACharBack.bmp"));
        if (family.Width != 800 || family.Height != 600 || sim.Width != 800 || sim.Height != 600)
        {
            throw new ContentError("Original family creation backgrounds are not 800×600");
        }

        _meters = PersonalityMeters.For(content, sim);
        _familyBackground = Upload(device, family);
        if (AllowElder)
        {
            for (int y = 97; y < 201; y++)
            for (int x = 394; x < 557; x++)
            {
                int source = y * sim.Width + 310 + (x - 394) % 80;
                sim.Rgba.AsSpan(source * 4, 4).CopyTo(sim.Rgba.AsSpan((y * sim.Width + x) * 4, 4));
            }
        }
        _simBackground = Upload(device, sim);
        _tileButton = new(content, device, loaded12, loaded10, loaded9, loaded8);

        PrepareControls(Family, _familyRecesses);
        PrepareControls(SimLayout, _selectorRecesses);

        void PrepareControls(HouseholdCreationLayout layout, List<DrawItem> recesses)
        {
            foreach (var button in layout.Buttons)
            {
                string key = button.Sheet;
                if (_buttonSheets.ContainsKey(key)) continue;
                bool selector = button.Key == key || PluginSelectorFrame.IsAgeRow(key);
                OriginalGameplayOverlay.Image Strip(bool sharp) => selector
                    ? SimsVectorUiKit.SelectorStrip(content, device, key, null, sharp)
                    : SimsVectorUiKit.AppearanceArrow(content, device, key, sharp);
                _buttonSheets[key] = Strip(false);
                _sharpButtons[key] = Strip(true);
                if (!selector) continue;
                var recess = SimsVectorUiKit.SelectorDeboss(key);
                const int pad = SimsVectorUiKit.DebossPadding;
                var bounds = new CGRect(button.Rect.X - pad, button.Rect.Y - pad, recess.Size.Width, recess.Size.Height);
                recesses.Add(new(recess, bounds));
                if (PluginSelectorFrame.IsAgeRow(key)) _ageRecesses.Add(new(recess, bounds));
            }
            foreach (var area in layout.WellsToDraw)
                recesses.Add(new(CreationWells.OriginalSize(area), area));
        }

        SimsBitmap peopleBitmap = new(content.Read("UIGraphics/cpanel/People/PeopleTemplate.bmp"));
        const int size = SimsNative.Plugins.PlumbobUI.PortraitSize;
        const int width = SimsVectorUiKit.FaceWidth, height = SimsVectorUiKit.FaceHeight;
        if (peopleBitmap.Width != size * 4 || peopleBitmap.Height != size)
            throw new ContentError("PeopleTemplate.bmp is not 180×45");

        byte[] peoplePixels = (byte[])peopleBitmap.Rgba.Clone();
        for (int col = 0; col < 4; col++)
        for (int y = 0; y < height; y++)
        {
            int inset = y == 0 || y == height - 1 ? 1 : 0;
            int start = (SimsVectorUiKit.FaceTop + y) * peopleBitmap.Width + col * size + SimsVectorUiKit.FaceLeft + inset;
            peoplePixels.AsSpan(start * 4, (width - 2 * inset) * 4).Clear();
        }

        _buttonSheets["memberFrame"] = Upload(device, peopleBitmap.Width, size, peoplePixels, magenta: true);
        _sharpButtons["memberFrame"] = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderPeopleTemplateStrip(openFace: true));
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

    private static OriginalGameplayOverlay.Image Upload(UIDevice device, SimsBitmap bitmap, bool magenta = false) =>
        Upload(device, bitmap.Width, bitmap.Height, bitmap.Rgba, magenta);

    private static OriginalGameplayOverlay.Image Upload(UIDevice device, int width, int height, byte[] pixels, bool magenta = false)
    {
        return OriginalGameplayOverlay.CreateImage(device, width, height, pixels, magenta: magenta);
    }

    private static (double Left, double Top, double Factor) Transform(CGSize canvas, float uiScale = 1f)
    {
        _ = uiScale;
        double factor = Math.Max(0.001, Math.Min(canvas.Width / 800.0, canvas.Height / 600.0));
        double left = (canvas.Width - 800.0 * factor) / 2.0;
        double top = (canvas.Height - 600.0 * factor) / 2.0;
        return (left, top, factor);
    }

    private OriginalGameplayOverlay.Image StripFor(string key) =>
        SimsBitmapFont.SharpTextEnabled ? _sharpButtons[key] : _buttonSheets[key];

    private CGRect DoneRect => Layout["done"];
    private CGRect CancelRect => Layout["cancel"];

    private bool HasFamilyName => !string.IsNullOrWhiteSpace(_familyName);
    private bool HasSimName => !string.IsNullOrWhiteSpace(_draft.Name);
    private bool CanFinishSim => HasSimName && _draft.HeadChoice is not null && _draft.BodyChoice is not null;
    private bool CanAddMember => _members.Count < 8 && HasFamilyName;
    private bool CanModifyMember => _selectedMember >= 0 && _selectedMember < _members.Count;
    private bool CanFinishFamily => _members.Any(static m => !m.Child) && HasFamilyName;

    public IReadOnlyList<DrawItem> DrawItems(CGSize canvas, float uiScale = 1f) => DrawItems(canvas, uiScale, out _);

    internal IReadOnlyList<DrawItem> DrawItems(CGSize canvas, float uiScale, out int previewAfter)
    {
        (double left, double top, double factor) = Transform(canvas, uiScale);
        double panelWidth = 800.0 * factor;
        double panelHeight = 600.0 * factor;
        var background = SimsBitmapFont.SharpTextEnabled ? CreationWells.Background
            : _page == Page.Family ? _familyBackground : _simBackground;
        List<DrawItem> items = [new DrawItem(background, new CGRect(left, top, panelWidth, panelHeight))];

        double topH = top > 0 ? Math.Ceiling(top) : 0;
        double bottomY = Math.Floor(top + panelHeight);
        if (topH > 0)
        {
            items.Add(new DrawItem(_outerFill, new CGRect(0, 0, canvas.Width, topH)));
        }

        if (top > 0 && canvas.Height > bottomY)
        {
            items.Add(new DrawItem(_outerFill, new CGRect(0, bottomY, canvas.Width, Math.Ceiling(canvas.Height - bottomY))));
        }

        if (left > 0)
        {
            double leftW = Math.Ceiling(left);
            double rightX = Math.Floor(left + panelWidth);
            double midY = topH;
            double midH = Math.Max(0.0, (top > 0 ? bottomY : canvas.Height) - midY);
            if (midH > 0)
            {
                items.Add(new DrawItem(_outerFill, new CGRect(0, midY, leftW, midH)));
                if (canvas.Width > rightX)
                {
                    items.Add(new DrawItem(_outerFill, new CGRect(rightX, midY, Math.Ceiling(canvas.Width - rightX), midH)));
                }
            }
        }

        void Caption(string id, string text, (byte, byte, byte)? color = null, PluginLabelStyle? style = null)
        {
            if (text.Length != 0)
                AddPart(_captions.Draw(text, Layout[id], style ?? Layout.Controls[id].LabelStyle!, color ?? DefaultTextColor));
        }

        if (SimsBitmapFont.SharpTextEnabled)
        {
            foreach (var recess in _page == Page.Family ? _familyRecesses : _selectorRecesses)
                AddPart(recess);
        }
        else if (_page == Page.Sim)
        {
            foreach (var recess in _ageRecesses) AddPart(recess);
        }
        previewAfter = items.Count - 1;
        void AddPart(OriginalGameplayOverlay.Part part)
        {
            var r = part.Rect;
            items.Add(new(part.Image, new(left + r.X * factor, top + r.Y * factor, r.Width * factor, r.Height * factor), part.UV));
        }

        void AddButton(string key, CGRect area, string caption, bool enabled)
        {
            int state = ClassicUi.ButtonState(_hoveredControl == key, _hoveredControl == key && _pressedControl == key, !enabled);
            var parts = _tileButton.Draw(area, caption, state);
            AddPart(parts.Face);
            AddPart(parts.Label);
        }

        _nameEditor.Draw(CreationWells.NameText(NameRect), AddPart, _field != Field.Bio);
        bool familyPage = _page == Page.Family;
        AddButton("done", DoneRect, familyPage ? _strings.Family(3, "Done") : _strings.Sim(11, "Done"),
            familyPage ? CanFinishFamily : CanFinishSim);
        AddButton("cancel", CancelRect, familyPage ? _strings.Family(4, "Cancel") : _strings.Sim(12, "Cancel"), true);
        foreach (var button in Layout.Buttons)
            AddPart(ClassicUi.Frame(StripFor(button.Sheet), button.Rect, SimButtonFrame(button.Key)));

        Caption("heading", familyPage ? _strings.Family(9, "CREATE A FAMILY") : _strings.Sim(15, "CREATE A SIM"));
        Caption("prompt", familyPage ? _strings.Family(12, "Enter Last Name:") : _strings.Sim(26, "Enter First Name:"));
        if (familyPage)
        {
            for (int index = 0; index < _members.Count; index++)
            {
                string id = $"caption{index}";
                var slot = Family[id];
                bool memberHovered = _hoveredControl == $"member:{index}";
                int memberFrame = ClassicUi.PortraitState(index == _selectedMember, memberHovered);
                AddPart(ClassicUi.Frame(StripFor("memberFrame"), Family.Portraits[index], memberFrame));
                var textColor = index == _selectedMember ? SelectedTextColor : (memberHovered ? HoverTextColor : DefaultTextColor);
                IReadOnlyList<string> lines = TryWrappedLines(_font, _members[index].Name, (int)slot.Width) ?? [_members[index].Name];
                double textTop = slot.MaxY - (_font.LineHeight * 2 + 2);
                int maxNameLines = Math.Min(2, lines.Count);
                for (int lineIndex = 0; lineIndex < maxNameLines; lineIndex++)
                {
                    string line = lines[lineIndex];
                    if (line.Length > 0)
                    {
                        var row = new CGRect(slot.X, textTop + lineIndex * _font.LineHeight, slot.Width, _font.LineHeight);
                        AddPart(_captions.Draw(line, row, Family.Controls[id].LabelStyle!, textColor));
                    }
                }
            }
        }
        else
        {
            Caption("personality", _strings.Sim(16, "PERSONALITY"));
            for (int index = 0; index < TraitKeys.Length; index++)
            {
                CGRect row = PersonalityRow(index);
                var traitColor = _hoveredControl == $"trait:{index}" ? HoverTextColor : DefaultTextColor;
                Caption($"trait{index}", _strings.Sim(17 + index, TraitKeys[index]), traitColor, _localizedTrait);
                var meter = _meters.Frame(_draft.Personality[index] / 100, false, SimsBitmapFont.SharpTextEnabled);
                AddPart(new(meter, row));
            }

            var pool = _meters.Frame(RemainingPoints, true, SimsBitmapFont.SharpTextEnabled);
            AddPart(new(pool, Sim["points"]));

            if (RemainingPoints < 25 || _draft.Zodiac is not null)
            {
                var personality = BuildTraitDictionary();
                int zodiac = OriginalGameplayLayout.Zodiac(personality, _draft.Zodiac ?? 0);
                string signText = "(" + _strings.Sign(zodiac - 1, OriginalGameplayLayout.Signs[zodiac - 1]) + ")";
                var signColor = _hoveredControl == "zodiac" ? HoverTextColor : DefaultTextColor;
                Caption("zodiac", signText, signColor);
            }

            string fullBioName = string.IsNullOrWhiteSpace(_familyName)
                ? _draft.Name
                : $"{_draft.Name} {_familyName}";
            string biographyLabel = _draft.Name.Length == 0
                ? _strings.Sim(24, "BIO")
                : _strings.Sim(25, "Bio for %s").Replace("%s", fullBioName, StringComparison.Ordinal);
            Caption("biotitle", biographyLabel);

            string biography = _field == Field.Bio ? WithCaret(_draft.Bio) : _draft.Bio;
            if (TryWrappedLines(_font, biography, (int)BioRect.Width - 25) is { } bioLines)
            {
                int startIdx = (_field == Field.Bio && bioLines.Count > 4) ? bioLines.Count - 4 : 0;
                int count = Math.Min(4, bioLines.Count - startIdx);
                for (int i = 0; i < count; i++)
                {
                    string line = bioLines[startIdx + i];
                    if (line.Length == 0) continue;
                    var row = new CGRect(BioRect.X + 2, BioRect.Y + 2 + i * _font.LineHeight, BioRect.Width - 2, _font.LineHeight);
                    AddPart(_captions.Draw(line, row, BioLine, HoverTextColor));
                }
            }
        }
        if (_error.Length > 0)
            Caption("error", _error, ErrorTextColor);

        if (RolloverTooltip(left, top, factor) is { } tip)
        {
            items.Add(tip);
        }

        return items;
    }

    private Dictionary<string, int> BuildTraitDictionary()
    {
        var dict = new Dictionary<string, int>(TraitKeys.Length, StringComparer.Ordinal);
        for (int i = 0; i < TraitKeys.Length; i++)
        {
            dict[TraitKeys[i]] = _draft.Personality[i];
        }

        return dict;
    }

    private static IReadOnlyList<string>? TryWrappedLines(SimsBitmapFont font, string text, int width)
    {
        try
        {
            return font.WrappedLines(text, width);
        }
        catch
        {
            return null;
        }
    }

    public void Hover(CGPoint point, CGSize canvas, bool quickTips, float uiScale = 1f)
    {
        (double left, double top, double factor) = Transform(canvas, uiScale);
        CGPoint logical = new((point.X - left) / factor, (point.Y - top) / factor);
        static CGPoint LogicalTopCenter(CGRect rect) => new(rect.MidX, rect.MinY - 1);

        string? nextTipText = null;
        CGPoint nextTipAnchor = new(logical.X, logical.Y - 1);

        if (_tileButton.Contains(DoneRect, logical))
        {
            _hoveredControl = (_page == Page.Family ? CanFinishFamily : CanFinishSim) ? "done" : null;
        }
        else if (_tileButton.Contains(CancelRect, logical))
        {
            _hoveredControl = "cancel";
        }
        else if (_page == Page.Family)
        {
            if (FamilyButtonAt(logical) is { } hit)
            {
                _hoveredControl = SimButtonFrame(hit.Key) == 3 ? null : hit.Key;
                nextTipText = _strings.Control(FamilyControl(hit.Key));
                nextTipAnchor = LogicalTopCenter(hit.Rect);
            }
            else
            {
                int hitIndex = -1;
                for (int i = 0; i < _members.Count; i++)
                {
                    if (MemberSlot(i).Contains(logical))
                    {
                        hitIndex = i;
                        break;
                    }
                }

                _hoveredControl = hitIndex >= 0 ? $"member:{hitIndex}" : null;
            }
        }
        else
        {
            int matchedButtonIndex = -1;
            CGRect matchedRect = CGRect.Zero;
            for (int i = 0; i < SimLayout.Buttons.Length; i++)
            {
                if (ButtonContains(SimLayout.Buttons[i], logical))
                {
                    matchedButtonIndex = i;
                    matchedRect = SimLayout.Buttons[i].Rect;
                    break;
                }
            }

            if (matchedButtonIndex >= 0)
            {
                _hoveredControl = SimLayout.Buttons[matchedButtonIndex].Key;
                nextTipText = ControlLabel(_hoveredControl);
                nextTipAnchor = LogicalTopCenter(matchedRect);
            }
            else if (ZodiacRect.Contains(logical))
            {
                _hoveredControl = (RemainingPoints < 25 || _draft.Zodiac is not null) ? "zodiac" : null;
                nextTipText = _strings.Sim(27, "");
                nextTipAnchor = LogicalTopCenter(ZodiacRect);
            }
            else
            {
                int traitIndex = -1;
                for (int i = 0; i < 5; i++)
                {
                    if (PersonalityRow(i).InsetBy(0, -3).Contains(logical))
                    {
                        traitIndex = i;
                        break;
                    }
                }

                if (traitIndex >= 0)
                {
                    _hoveredControl = $"trait:{traitIndex}";
                    nextTipText = _strings.Sim(27, "");
                }
                else
                {
                    _hoveredControl = null;
                    if (Sim.PersonalityArea.Contains(logical))
                    {
                        nextTipText = _strings.Sim(27, "");
                    }
                }
            }
        }

        if (nextTipText is not null && string.IsNullOrWhiteSpace(nextTipText))
        {
            nextTipText = null;
        }

        if (!string.Equals(nextTipText, _rolloverTipText, StringComparison.Ordinal))
        {
            _rolloverTipText = nextTipText;
            _rolloverTipStartedAt = null;
        }

        if (nextTipText is not null)
        {
            _rolloverTipAnchor = nextTipAnchor;
        }

        if (quickTips != _rolloverTipQuickTips)
        {
            _rolloverTipStartedAt = null;
            _rolloverTipQuickTips = quickTips;
        }

        _quickTips = quickTips;
    }

    public void ClearHover()
    {
        _hoveredControl = null;
        _pressedControl = null;
        _nameEditor.CancelDrag();
        _rolloverTipText = null;
        _rolloverTipStartedAt = null;
    }

    private DrawItem? RolloverTooltip(double left, double top, double factor)
    {
        if (string.IsNullOrEmpty(_rolloverTipText) ||
            PlacementTooltip.Progress(ref _rolloverTipStartedAt, _quickTips) is not { } progress)
        {
            return null;
        }

        OriginalGameplayOverlay.Image image;
        if (_rolloverTipCache.TryGetValue(_rolloverTipText, out OriginalGameplayOverlay.Image cached))
        {
            image = cached;
        }
        else
        {
            try
            {
                image = OriginalGameplayOverlay.CreateImage(_device, PlacementTooltip.RasterizeHiDpi(_rolloverTipText, _tooltipFont));
                _rolloverTipCache[_rolloverTipText] = image;
            }
            catch
            {
                return null;
            }
        }

        CGSize scaledSize = new(image.Size.Width * factor, image.Size.Height * factor);
        CGSize panelSize = new(800.0 * factor, 600.0 * factor);
        CGPoint panelAnchor = new(_rolloverTipAnchor.X * factor, _rolloverTipAnchor.Y * factor);
        CGRect rect = PlacementTooltip.Rect(scaledSize, panelAnchor, panelSize).OffsetBy(left, top);
        double lift = (1.0 - progress) * 2.0 * factor;
        return new DrawItem(
            image,
            new CGRect(rect.MinX, rect.MinY + lift, rect.Width, rect.Height));
    }

    public IReadOnlyList<(string Label, CGRect Rect)> Controls(CGSize canvas, float uiScale = 1f)
    {
        (double left, double top, double factor) = Transform(canvas, uiScale);
        CGRect Scaled(CGRect value) =>
            new(left + value.MinX * factor, top + value.MinY * factor, value.Width * factor, value.Height * factor);

        List<(string Label, CGRect Rect)> items = [];
        if (_page == Page.Family)
        {
            items.Add((_strings.Control("familyName"), Scaled(NameRect)));
            foreach (var button in Family.Buttons)
                items.Add((_strings.Control(FamilyControl(button.Key)), Scaled(button.Rect)));
            items.Add((_strings.Control("familyDone"), Scaled(DoneRect)));
            items.Add((_strings.Control("familyCancel"), Scaled(CancelRect)));
            for (int index = 0; index < _members.Count; index++)
            {
                Draft member = _members[index];
                string age = member.Age == "elder" ? _elderLabel! : member.Child ? _strings.Sim(1, "Child") : _strings.Sim(0, "Adult");
                string selected = index == _selectedMember ? "✓ " : "";
                items.Add(($"{selected}{member.Name} · {age}", Scaled(MemberSlot(index))));
            }

            return items;
        }

        items.Add((_strings.Control("simName"), Scaled(NameRect)));
        foreach (var control in SimLayout.Buttons)
            items.Add((ControlLabel(control.Key), Scaled(control.Rect)));

        items.Add((_strings.Control("personality"), Scaled(Sim.PersonalityArea)));
        items.Add((_strings.Control("zodiac"), Scaled(ZodiacRect)));
        items.Add((ControlLabel("biography"), Scaled(BioRect)));
        items.Add((_strings.Control("simDone"), Scaled(DoneRect)));
        items.Add((_strings.Control("simCancel"), Scaled(CancelRect)));
        return items;
    }

    public string ControlLabel(string key)
    {
        if (string.Equals(key, "biography", StringComparison.Ordinal))
        {
            return _draft.Name.Length == 0
                ? _strings.Sim(24, "BIO")
                : _strings.Sim(25, "Bio for %s").Replace("%s", _draft.Name, StringComparison.Ordinal);
        }

        return key == "elder" && _elderLabel != null ? _elderLabel : _strings.Control(key);
    }

    public static CGRect MemberSlot(int index)
    {
        var portrait = Family.Portraits[index];
        return new(portrait.X - 20, portrait.Y - 14, 85, 105);
    }

    private static CGRect PersonalityRow(int index) => Sim.Rows[index];

    private int RemainingPoints
    {
        get
        {
            int sum = 0;
            for (int i = 0; i < _draft.Personality.Length; i++)
            {
                sum += _draft.Personality[i];
            }

            return Math.Max(0, 25 - sum / 100);
        }
    }

    private bool ButtonContains(Icon button, CGPoint logical) =>
        button.Sheet == button.Key || PluginSelectorFrame.IsAgeRow(button.Sheet)
            ? SimsVectorUiKit.SelectorContains(StripFor(button.Sheet), button.Rect, logical)
            : button.Rect.Contains(logical);

    private (string Key, CGRect Rect)? FamilyButtonAt(CGPoint logical)
    {
        foreach (var button in Family.Buttons)
            if (ButtonContains(button, logical)) return (button.Key, button.Rect);
        return null;
    }

    private void FocusName()
    {
        _field = _page == Page.Family ? Field.Family : Field.Sim;
        _nameEditor.Reset(CurrentFieldText, _page == Page.Family
            ? HouseholdCreationRequest.TextField.FamilyName : HouseholdCreationRequest.TextField.FirstName);
    }

    internal bool BeginNamePress(CGPoint point, CGSize canvas, bool extend)
    {
        if (Submitting) return false;
        var (left, top, scale) = Transform(canvas);
        CGPoint logical = new((point.X - left) / scale, (point.Y - top) / scale);
        if (!NameRect.Contains(logical)) return false;
        _error = "";
        if (_field == Field.Bio) FocusName();
        _nameEditor.Press(logical.X, CreationWells.NameText(NameRect), extend);
        return true;
    }

    internal bool DragName(CGPoint point, CGSize canvas, bool release)
    {
        if (!_nameEditor.Dragging) return false;
        var (left, _, scale) = Transform(canvas);
        _nameEditor.Drag((point.X - left) / scale, CreationWells.NameText(NameRect), release);
        return true;
    }

    internal bool NameKey(LiveController.Key key, bool extend, bool shortcut)
    {
        if (_field == Field.Bio || key is not (LiveController.Key.Left or LiveController.Key.Right or
            LiveController.Key.Home or LiveController.Key.End or LiveController.Key.Backspace or LiveController.Key.Delete) &&
            !(shortcut && key is LiveController.Key.Character)) return false;
        _nameEditor.Handle(key, extend, shortcut);
        SetCurrentFieldText(_nameEditor.Text);
        return true;
    }

    internal bool BeginSelectorPress(CGPoint point, CGSize canvas, bool quickTips)
    {
        if (Submitting) return false;
        Hover(point, canvas, quickTips);
        var buttons = Layout.Buttons;
        if (_hoveredControl == null || _hoveredControl is not ("done" or "cancel") &&
            (!buttons.Any(b => b.Key == _hoveredControl) || SimButtonFrame(_hoveredControl) == 3))
            return false;
        _pressedControl = _hoveredControl;
        return true;
    }

    internal bool EndSelectorPress(CGPoint point, CGSize canvas, bool quickTips)
    {
        Hover(point, canvas, quickTips);
        bool accept = _pressedControl != null && _pressedControl == _hoveredControl;
        _pressedControl = null;
        return accept;
    }

    private int SimButtonFrame(string key)
    {
        if (SaveExisting != null && key is "adult" or "child" or "elder" or "male" or "female")
            return key == _draft.Age || key == (_draft.Female ? "female" : "male") ? 1 : 3;
        int baseFrame = key switch
        {
            "addPerson" => CanAddMember ? 0 : 3,
            "deletePerson" or "editPerson" => CanModifyMember ? 0 : 3,
            "adult" or "child" or "elder" => _draft.Age == key ? 1 : 0,
            "female" => _draft.Female ? 1 : 0,
            "male" => _draft.Female ? 0 : 1,
            "light" => _draft.Skin == "lgt" ? 1 : 0,
            "medium" => _draft.Skin == "med" ? 1 : 0,
            "dark" => _draft.Skin == "drk" ? 1 : 0,
            "previousHead" or "nextHead" => (_appearanceCatalog?.Heads.Count ?? 0) > 1 ? 0 : 3,
            _ => (_appearanceCatalog?.Bodies.Count ?? 0) > 1 ? 0 : 3,
        };

        if (baseFrame == 0)
        {
            if (_pressedControl == key && _hoveredControl == key) return 1;
            if (string.Equals(_hoveredControl, key, StringComparison.Ordinal)) return 2;
        }

        return baseFrame;
    }

    public IReadOnlyDictionary<int, CGRect> PreviewRects(CGSize canvas, float uiScale = 1f)
    {
        (double left, double top, double factor) = Transform(canvas, uiScale);
        var rects = new Dictionary<int, CGRect>();
        if (_page == Page.Sim)
        {
            if (AppearancePreviewRect(canvas, uiScale) is { } rect)
            {
                rects[0] = rect;
            }

            return rects;
        }

        for (int index = 0; index < _members.Count; index++)
        {
            CGRect slot = Family.Portraits[index];
            rects[index + 1] = new CGRect(
                left + (slot.MinX + SimsVectorUiKit.FaceLeft) * factor,
                top + (slot.MinY + SimsVectorUiKit.FaceTop) * factor,
                SimsVectorUiKit.FaceWidth * factor,
                SimsVectorUiKit.FaceHeight * factor);
        }

        return rects;
    }

    public IReadOnlyDictionary<int, (string Gender, string Age, string Skin, string HeadChoice, string BodyChoice)> MemberPreviewSelections()
    {
        var result = new Dictionary<int, (string Gender, string Age, string Skin, string HeadChoice, string BodyChoice)>();
        for (int index = 0; index < _members.Count; index++)
        {
            Draft member = _members[index];
            if (member.HeadChoice is not { } head || member.BodyChoice is not { } body)
            {
                continue;
            }

            result[index + 1] = (member.Female ? "f" : "m", member.Age, member.Skin, head, body);
        }

        return result;
    }

    public bool ShowsFamilyPage => _page == Page.Family;

    public CGRect? AppearancePreviewRect(CGSize canvas, float uiScale = 1f)
    {
        if (_page != Page.Sim)
        {
            return null;
        }

        (double left, double top, double factor) = Transform(canvas, uiScale);
        return new CGRect(
            left + FigureRect.MinX * factor,
            top + FigureRect.MinY * factor,
            FigureRect.Width * factor,
            FigureRect.Height * factor);
    }

    public (string Gender, string Age, string Skin, string HeadChoice, string BodyChoice)? AppearancePreviewSelection()
    {
        if (_appearanceCatalog is null || _draft.HeadChoice is not { } headChoice || _draft.BodyChoice is not { } bodyChoice)
        {
            return null;
        }

        return (_draft.Female ? "f" : "m", _draft.Age, _draft.Skin, headChoice, bodyChoice);
    }

    public void Click(
        CGPoint point,
        CGSize canvas,
        Action<HouseholdCreationRequest> submit,
        System.Action? cancel = null,
        Action<int>? delete = null,
        Action<string, string, string>? appearanceCatalog = null,
        Action<string, string, string, string, string>? previewAppearance = null) =>
        Click(point, canvas, 1f, submit, cancel, delete, appearanceCatalog, previewAppearance);

    public void Click(
        CGPoint point,
        CGSize canvas,
        float uiScale,
        Action<HouseholdCreationRequest> submit,
        System.Action? cancel = null,
        Action<int>? delete = null,
        Action<string, string, string>? appearanceCatalog = null,
        Action<string, string, string, string, string>? previewAppearance = null)
    {
        ArgumentNullException.ThrowIfNull(submit);
        if (Submitting)
        {
            return;
        }

        (double left, double top, double factor) = Transform(canvas, uiScale);
        CGPoint logical = new((point.X - left) / factor, (point.Y - top) / factor);
        _error = "";
        if (BeginNamePress(point, canvas, false))
        {
            _nameEditor.CancelDrag();
            return;
        }

        if (_page == Page.Family)
        {
            for (int index = 0; index < _members.Count; index++)
            {
                if (MemberSlot(index).Contains(logical))
                {
                    _selectedMember = index;
                    PlaySound?.Invoke("ui_click");
                    return;
                }
            }

            string? familyButton = FamilyButtonAt(logical)?.Key;
            if (familyButton == "addPerson")
            {
                if (!CanAddMember) return;
                PlaySound?.Invoke("ui_click");
                ClearHover();
                _page = Page.Sim;
                _draft = new Draft();
                _editingMember = null;
                FocusName();
                ResetAppearance(appearanceCatalog);
                return;
            }

            if (familyButton == "editPerson")
            {
                if (!CanModifyMember) return;
                PlaySound?.Invoke("ui_click");
                ClearHover();
                _page = Page.Sim;
                _draft = _members[_selectedMember].Clone();
                _editingMember = _selectedMember;
                FocusName();
                _appearanceCatalog = null;
                RequestCurrentAppearance(appearanceCatalog);
                return;
            }

            if (familyButton == "deletePerson")
            {
                if (!CanModifyMember) return;
                PlaySound?.Invoke("ui_click");
                delete?.Invoke(_selectedMember);
                return;
            }

            if (_tileButton.Contains(CancelRect, logical))
            {
                PlaySound?.Invoke("ui_click");
                cancel?.Invoke();
                return;
            }

            if (_tileButton.Contains(DoneRect, logical))
            {
                if (!CanFinishFamily) return;
                PlaySound?.Invoke("ui_click");
                try
                {
                    var memberModels = new HouseholdCreationRequest.Member[_members.Count];
                    for (int i = 0; i < _members.Count; i++)
                    {
                        memberModels[i] = _members[i].ToMember();
                    }

                    var request = new HouseholdCreationRequest(_familyName, memberModels);
                    request.Validate();
                    submit(request);
                }
                catch (Exception ex)
                {
                    _error = Truncate(ex.Message, 100);
                }

                return;
            }
        }
        else
        {
            if (ZodiacRect.Contains(logical))
            {
                var traits = BuildTraitDictionary();
                int current = OriginalGameplayLayout.Zodiac(traits, _draft.Zodiac ?? 0);
                int selected = current % 12 + 1;
                if (OriginalGameplayLayout.ZodiacPersonality(selected) is { } profile)
                {
                    int[] updated = new int[TraitKeys.Length];
                    for (int i = 0; i < TraitKeys.Length; i++)
                    {
                        updated[i] = profile.TryGetValue(TraitKeys[i], out int val) ? val : 0;
                    }

                    _draft.Personality = updated;
                }

                _draft.Zodiac = selected;
                PlaySound?.Invoke("ui_cac_personpts");
                return;
            }

            if (BioRect.Contains(logical))
            {
                _field = Field.Bio;
                _caretOffset = TextElementCount(_draft.Bio);
                return;
            }

            foreach (Icon control in SimLayout.Buttons)
            {
                if (!ButtonContains(control, logical))
                {
                    continue;
                }

                if (SaveExisting != null && control.Key is "adult" or "child" or "elder" or "male" or "female") return;
                switch (control.Key)
                {
                    case "light":
                    case "medium":
                    case "dark":
                        PlaySound?.Invoke("ui_click");
                        string skin = control.Key switch { "light" => "lgt", "medium" => "med", _ => "drk" };
                        if (!string.Equals(_draft.Skin, skin, StringComparison.Ordinal))
                        {
                            RememberCurrentAppearance();
                            _draft.Skin = skin;
                            ResetAppearance(appearanceCatalog);
                        }

                        break;
                    case "adult":
                    case "child":
                    case "elder":
                        PlaySound?.Invoke("ui_click");
                        if (_draft.Age != control.Key)
                        {
                            RememberCurrentAppearance();
                            _draft.Age = control.Key;
                            RestoreCachedAppearanceIndices();
                            ResetAppearance(appearanceCatalog);
                        }

                        break;
                    case "male":
                    case "female":
                        PlaySound?.Invoke("ui_click");
                        if (_draft.Female != (control.Key == "female"))
                        {
                            RememberCurrentAppearance();
                            _draft.Female = !_draft.Female;
                            RestoreCachedAppearanceIndices();
                            ResetAppearance(appearanceCatalog);
                        }

                        break;
                    default:
                        if (SimButtonFrame(control.Key) == 3)
                        {
                            return;
                        }

                        int offset = control.Key.StartsWith("previous", StringComparison.Ordinal) ? -1 : 1;
                        if (control.Key.EndsWith("Head", StringComparison.Ordinal))
                        {
                            CycleHead(offset);
                            PlaySound?.Invoke("ui_cac_cyclehead");
                        }
                        else
                        {
                            CycleBody(offset);
                            PlaySound?.Invoke("ui_cac_cycleparts");
                        }

                        RequestPreviewForCurrentSelection(previewAppearance);
                        break;
                }

                return;
            }

            for (int index = 0; index < 5; index++)
            {
                CGRect row = PersonalityRow(index);
                if (!row.InsetBy(0, -3).Contains(logical))
                {
                    continue;
                }

                int current = _draft.Personality[index] / 100;
                bool raising = HouseholdPersonalityEditor.Increasing(logical.X - row.MinX, current);
                int[]? next = HouseholdPersonalityEditor.Step(_draft.Personality, index, raising);
                if (next is null || next.AsSpan().SequenceEqual(_draft.Personality))
                {
                    return;
                }

                _draft.Personality = next;
                _draft.Zodiac = null;
                PlaySound?.Invoke("ui_cac_personpts");
                return;
            }

            if (_tileButton.Contains(CancelRect, logical))
            {
                PlaySound?.Invoke("ui_click");
                if (SaveExisting != null) { cancel?.Invoke(); return; }
                ClearPreview?.Invoke();
                _page = Page.Family;
                FocusName();
                return;
            }

            if (_tileButton.Contains(DoneRect, logical))
            {
                if (!CanFinishSim) return;
                PlaySound?.Invoke("ui_click");
                void Finish()
                {
                    try
                    {
                        if (SaveExisting != null)
                        {
                            var draft = _draft.Clone();
                            if (draft.Skin == _originalSkin)
                            {
                                if (_originalHead < 0 && draft.HeadIndex == 0) draft.HeadChoice = null;
                                if (_originalBody < 0 && draft.BodyIndex == 0) draft.BodyChoice = null;
                            }
                            SaveExisting(draft.ToMember());
                            return;
                        }
                        _draft.ToMember().Validate();
                        Draft saved = _draft.Clone();
                        if (_editingMember is { } editingIdx && editingIdx >= 0 && editingIdx < _members.Count)
                        {
                            _members[editingIdx] = saved;
                            _selectedMember = editingIdx;
                        }
                        else
                        {
                            _members.Add(saved);
                            _selectedMember = _members.Count - 1;
                        }

                        ClearPreview?.Invoke();
                        _page = Page.Family;
                        FocusName();
                    }
                    catch (Exception ex)
                    {
                        _error = Truncate(ex.Message, 100);
                    }
                }

                if (SaveExisting == null && RemainingPoints > 0 && ConfirmUnspent is not null)
                {
                    ConfirmUnspent(Finish);
                }
                else
                {
                    Finish();
                }
            }
        }
    }

    public void DeleteMember(int index)
    {
        if (Submitting || index < 0 || index >= _members.Count)
        {
            return;
        }

        ClearHover();
        _members.RemoveAt(index);
        _selectedMember = -1;
    }

    public bool SubmitFamilyIfReady(Action<HouseholdCreationRequest> submit)
    {
        ArgumentNullException.ThrowIfNull(submit);
        if (_page != Page.Family || !CanFinishFamily)
        {
            return false;
        }

        Click(new CGPoint(DoneRect.MidX, DoneRect.MidY), new CGSize(800, 600), 1f, submit);
        return true;
    }

    public bool Key(string key, System.Action? cancel = null)
    {
        if (key == "\u001b")
        {
            if (SaveExisting != null) { cancel?.Invoke(); return true; }
            if (_page == Page.Sim)
            {
                ClearPreview?.Invoke();
                _page = Page.Family;
                FocusName();
            }
            else
            {
                cancel?.Invoke();
            }

            return true;
        }

        if (key == "\t")
        {
            if (_page == Page.Sim)
            {
                if (_field == Field.Bio)
                {
                    FocusName();
                }
                else
                {
                    _field = Field.Bio;
                    _caretOffset = TextElementCount(_draft.Bio);
                }
            }

            return true;
        }

        if (key == "\r" || key == "\n")
        {
            if (_page == Page.Sim && _field == Field.Bio)
            {
                EditCurrentField("\n");
                return true;
            }

            if (_page == Page.Sim)
            {
                Click(new CGPoint(DoneRect.MidX, DoneRect.MidY), new CGSize(800, 600), 1f, _ => { });
            }

            return true;
        }

        if (_field != Field.Bio)
        {
            LiveController.Key? command = key switch
            {
                "\uf702" => new LiveController.Key.Left(),
                "\uf703" => new LiveController.Key.Right(),
                "\uf729" => new LiveController.Key.Home(),
                "\uf72b" => new LiveController.Key.End(),
                "\u007f" or "\b" => new LiveController.Key.Backspace(),
                "\uf728" => new LiveController.Key.Delete(),
                "\uf700" or "\uf701" or "\uf72c" or "\uf72d" => new LiveController.Key.Up(),
                _ => null
            };
            if (command != null) _nameEditor.Handle(command, false, false);
            else _nameEditor.Insert(key);
            SetCurrentFieldText(_nameEditor.Text);
            return true;
        }

        if (key == "\uf702")
        {
            _caretOffset = Math.Max(0, _caretOffset - 1);
            return true;
        }

        if (key == "\uf703")
        {
            _caretOffset = Math.Min(TextElementCount(CurrentFieldText), _caretOffset + 1);
            return true;
        }

        if (key == "\uf729")
        {
            _caretOffset = 0;
            return true;
        }

        if (key == "\uf72b")
        {
            _caretOffset = TextElementCount(CurrentFieldText);
            return true;
        }

        EditCurrentField(key);
        return true;
    }

    private string CurrentFieldText => _field switch
    {
        Field.Family => _familyName,
        Field.Sim => _draft.Name,
        Field.Bio => _draft.Bio,
        _ => "",
    };

    private void SetCurrentFieldText(string value)
    {
        switch (_field)
        {
            case Field.Family:
                _familyName = value;
                break;
            case Field.Sim:
                _draft.Name = value;
                break;
            case Field.Bio:
                _draft.Bio = value;
                break;
        }
    }

    private static int TextElementCount(string value) =>
        value.Length == 0 ? 0 : StringInfo.ParseCombiningCharacters(value).Length;

    private static int CharIndexForElement(string value, int elementOffset, int[]? starts = null)
    {
        int[] boundaries = starts ?? (value.Length == 0 ? [] : StringInfo.ParseCombiningCharacters(value));
        if (elementOffset <= 0 || boundaries.Length == 0)
        {
            return 0;
        }

        return elementOffset >= boundaries.Length ? value.Length : boundaries[elementOffset];
    }

    private void EditCurrentField(string key)
    {
        string value = CurrentFieldText;
        HouseholdCreationRequest.TextField textField = _field switch
        {
            Field.Family => HouseholdCreationRequest.TextField.FamilyName,
            Field.Sim => HouseholdCreationRequest.TextField.FirstName,
            Field.Bio => HouseholdCreationRequest.TextField.Biography,
            _ => HouseholdCreationRequest.TextField.FamilyName,
        };

        int[] boundaries = value.Length == 0 ? [] : StringInfo.ParseCombiningCharacters(value);
        int elementCount = boundaries.Length;
        int boundedOffset = Math.Clamp(_caretOffset, 0, elementCount);

        if (key == "\u007f" || key == "\b")
        {
            if (boundedOffset <= 0)
            {
                return;
            }

            int start = boundaries[boundedOffset - 1];
            int end = boundedOffset < elementCount ? boundaries[boundedOffset] : value.Length;
            value = value.Remove(start, end - start);
            _caretOffset = boundedOffset - 1;
        }
        else if (key == "\uf728")
        {
            if (boundedOffset >= elementCount)
            {
                return;
            }

            int start = boundaries[boundedOffset];
            int end = (boundedOffset + 1) < elementCount ? boundaries[boundedOffset + 1] : value.Length;
            value = value.Remove(start, end - start);
            _caretOffset = boundedOffset;
        }
        else
        {
            if (!HouseholdCreationRequest.CanInsert(key, value, textField))
            {
                return;
            }

            int insertAt = CharIndexForElement(value, boundedOffset, boundaries);
            value = value.Insert(insertAt, key);
            _caretOffset = boundedOffset + TextElementCount(key);
        }

        SetCurrentFieldText(value);
    }

    private string WithCaret(string value)
    {
        int splitAt = CharIndexForElement(value, _caretOffset);
        return string.Concat(value.AsSpan(0, splitAt), "|", value.AsSpan(splitAt));
    }

    public void Failed(string message)
    {
        Submitting = false;
        _error = Truncate(message ?? "", 100);
    }

    public void PreviewFailed(string message) =>
        _error = Truncate(message ?? "", 100);

    private static string Truncate(string value, int maxChars) =>
        value.Length <= maxChars ? value : value[..maxChars];

    public void SetAppearanceCatalog(HouseholdAppearanceCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        string expectedGender = _draft.Female ? "f" : "m";
        string expectedAge = _draft.Age;
        if (!string.Equals(catalog.Gender, expectedGender, StringComparison.Ordinal) ||
            !string.Equals(catalog.Age, expectedAge, StringComparison.Ordinal) ||
            !string.Equals(catalog.Skin, _draft.Skin, StringComparison.Ordinal))
        {
            return;
        }

        _appearanceCatalog = catalog;
        var cached = _draft.AppearanceSelections.Selection(catalog.Gender, catalog.Age);
        int headIndex = HouseholdAppearanceSelectionCache.Sanitized(cached?.Head ?? _draft.HeadIndex, catalog.Heads.Count);
        int bodyIndex = HouseholdAppearanceSelectionCache.Sanitized(cached?.Body ?? _draft.BodyIndex, catalog.Bodies.Count);
        _draft.HeadIndex = Math.Max(0, headIndex);
        _draft.BodyIndex = Math.Max(0, bodyIndex);
        if (headIndex >= 0)
        {
            _draft.HeadChoice = catalog.Heads[headIndex].Id;
        }

        if (bodyIndex >= 0)
        {
            HouseholdAppearanceCatalog.Choice body = catalog.Bodies[bodyIndex];
            _draft.BodyChoice = body.Id;
            _draft.BodyType = body.BodyType;
        }

        RememberCurrentAppearance();
    }

    private void ResetAppearance(Action<string, string, string>? requestAppearance)
    {
        _appearanceCatalog = null;
        _draft.HeadChoice = null;
        _draft.BodyChoice = null;
        _draft.BodyType = "fit";
        ClearPreview?.Invoke();
        RequestCurrentAppearance(requestAppearance);
    }

    private void RequestCurrentAppearance(Action<string, string, string>? requestAppearance) =>
        requestAppearance?.Invoke(_draft.Female ? "f" : "m", _draft.Age, _draft.Skin);

    private void RequestPreviewForCurrentSelection(Action<string, string, string, string, string>? requestPreview)
    {
        if (AppearancePreviewSelection() is not { } selection)
        {
            return;
        }

        requestPreview?.Invoke(selection.Gender, selection.Age, selection.Skin, selection.HeadChoice, selection.BodyChoice);
    }

    private void CycleHead(int offset)
    {
        IReadOnlyList<HouseholdAppearanceCatalog.Choice>? choices = _appearanceCatalog?.Heads;
        if (choices is null || choices.Count == 0)
        {
            return;
        }

        int current = _draft.HeadIndex;
        for (int i = 0; i < choices.Count; i++)
        {
            if (string.Equals(choices[i].Id, _draft.HeadChoice, StringComparison.Ordinal))
            {
                current = i;
                break;
            }
        }

        int next = (current + offset + choices.Count) % choices.Count;
        _draft.HeadIndex = next;
        _draft.HeadChoice = choices[next].Id;
        RememberCurrentAppearance();
    }

    private void CycleBody(int offset)
    {
        IReadOnlyList<HouseholdAppearanceCatalog.Choice>? choices = _appearanceCatalog?.Bodies;
        if (choices is null || choices.Count == 0)
        {
            return;
        }

        int current = _draft.BodyIndex;
        for (int i = 0; i < choices.Count; i++)
        {
            if (string.Equals(choices[i].Id, _draft.BodyChoice, StringComparison.Ordinal))
            {
                current = i;
                break;
            }
        }

        int next = (current + offset + choices.Count) % choices.Count;
        HouseholdAppearanceCatalog.Choice choice = choices[next];
        _draft.BodyIndex = next;
        _draft.BodyChoice = choice.Id;
        _draft.BodyType = choice.BodyType;
        RememberCurrentAppearance();
    }

    private void RememberCurrentAppearance()
    {
        string gender = _draft.Female ? "f" : "m";
        string age = _draft.Age;
        if (_appearanceCatalog is not null &&
            string.Equals(_appearanceCatalog.Gender, gender, StringComparison.Ordinal) &&
            string.Equals(_appearanceCatalog.Age, age, StringComparison.Ordinal))
        {
            for (int i = 0; i < _appearanceCatalog.Heads.Count; i++)
            {
                if (string.Equals(_appearanceCatalog.Heads[i].Id, _draft.HeadChoice, StringComparison.Ordinal))
                {
                    _draft.HeadIndex = i;
                    break;
                }
            }

            for (int i = 0; i < _appearanceCatalog.Bodies.Count; i++)
            {
                if (string.Equals(_appearanceCatalog.Bodies[i].Id, _draft.BodyChoice, StringComparison.Ordinal))
                {
                    _draft.BodyIndex = i;
                    break;
                }
            }
        }

        _draft.AppearanceSelections.Remember(
            new HouseholdAppearanceSelectionCache.Indices(_draft.HeadIndex, _draft.BodyIndex),
            gender,
            age);
    }

    private void RestoreCachedAppearanceIndices()
    {
        string gender = _draft.Female ? "f" : "m";
        string age = _draft.Age;
        var cached = _draft.AppearanceSelections.Selection(gender, age);
        _draft.HeadIndex = Math.Max(0, cached?.Head ?? 0);
        _draft.BodyIndex = Math.Max(0, cached?.Body ?? 0);
    }

    public void ShowSimPreview()
    {
        _page = Page.Sim;
        _draft = new Draft();
        FocusName();
    }
}
