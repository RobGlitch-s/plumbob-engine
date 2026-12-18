using System.Globalization;
using System.Numerics;
using SimsSDL;

namespace SimsSDL.UI;

public sealed class OriginalBuildOverlay
{
    public abstract record Action
    {
        private protected Action() { }

        public sealed record Page(int Offset) : Action;
        public sealed record Select(ushort Id) : Action;
        public sealed record Kind(BuildCatalogPage.CatalogKind Value) : Action;
        public sealed record ObjectTool(OriginalBuildObjectTool Tool) : Action;
        public sealed record SelectObject(uint Guid) : Action;
        public sealed record Terrain : Action
        {
            public static readonly Terrain Instance = new();
        }
        public sealed record TerrainMode(TerrainBrushMode Mode) : Action;
        public sealed record RoofPitch(float Pitch) : Action;
        public sealed record RoofAuto(int Style) : Action;
        public sealed record RoofTrim(int Choice) : Action;
        public sealed record RoofDraw(int Shape) : Action;
        public sealed record History(ConstructionHistoryAction Value) : Action;
        public sealed record Eyedropper : Action
        {
            public static readonly Eyedropper Instance = new();
        }
        public sealed record FoundationHeight(int Index) : Action;
        public sealed record FoundationMode(int Mode) : Action;
    }

    private static readonly (TerrainBrushMode Mode, string Label)[] TerrainModes =
    [
        (TerrainBrushMode.Lower, "Lower terrain"),
        (TerrainBrushMode.Level, "Level terrain"),
        (TerrainBrushMode.Raise, "Raise terrain"),
        (TerrainBrushMode.Grass, "Grass")
    ];

    private static readonly float[] RoofPitchValues = [0f, 0.4f, 0.6f, 1f];
    private const int RoofTileColumns = 4;
    private const int FoundationTileColumns = 4;
    private const double PanelBlockX = 596.0;
    private const int AutoRoofCount = 3;
    private const double RoofShapeStartX = PanelBlockX;
    private const double RoofPitchX = RoofShapeStartX + RoofTileColumns * 45.0 + 6.0;
    private const double RoofShapeBlockWidth = RoofTileColumns * 45.0 + 6.0 + 38.0;
    private const double FoundationPanelX = PanelBlockX;
    private const double RoofPatternGap = 8.0;

    private static readonly (string Title, string Description)[] RoofShapeText =
    [
        ("Automatic Hip Roof", "Every room is covered by a roof that slopes down on all sides, the way roofs have always been built here."),
        ("Automatic Gable Roof", "Covers every room with gable roofs in one go. Click any piece afterwards to change its pitch or trim, press , or . to turn it, or Delete to remove it."),
        ("No Automatic Roof", "Rooms are left open to the sky, so you can cover the house with roofs you draw yourself."),
        ("Gable Roof", "Drag across the house to draw a roof with two slopes and a peaked wall at each end. Press , or . to turn the ridge. Hold Ctrl and drag to remove drawn roofs."),
        ("Hip Roof", "Drag across the house to draw a roof that slopes down on all four sides. Hold Ctrl and drag to remove drawn roofs."),
        ("Shed Roof", "Drag to draw a roof with a single slope, good for porches and lean-tos. Press , or . to turn the slope. Hold Ctrl and drag to remove drawn roofs."),
        ("Dormer", "Point at a sloped roof and click to raise a dormer facing down the slope. Pick a window on the right to set it in the dormer's front, or click a dormer you already built to change its window. Hold Ctrl and drag to remove drawn roofs."),
    ];

    private static readonly (string Title, string Description)[] RoofTrimText =
    [
        ("No Roof Trim", "Roof edges stay thin, the way roofs have always looked here. Applies to the selected roof, or to the whole lot when no roof is selected."),
        ("Roof Trim Matching the Roof", "A board along the roof edges in a darker shade of the roof. Applies to the selected roof, or to the whole lot when no roof is selected."),
        ("White Roof Trim", "A white board along the roof edges. Applies to the selected roof, or to the whole lot when no roof is selected."),
    ];

    private static readonly HashSet<int> EnabledTools = BuildEnabledTools();

    private readonly UIDevice _device;
    private readonly SimsBitmapFont _tooltipFont;
    private readonly OriginalGameplayOverlay.Image _universal;
    private readonly OriginalGameplayOverlay.Image _vectorUniversal;
    private OriginalGameplayOverlay.Image ActiveUniversal => SimsBitmapFont.SharpTextEnabled ? _vectorUniversal : _universal;
    private readonly OriginalGameplayOverlay.Image _patch;
    private readonly OriginalGameplayOverlay.Image _vectorPatch;
    private OriginalGameplayOverlay.Image ActivePatch => SimsBitmapFont.SharpTextEnabled ? _vectorPatch : _patch;
    private readonly OriginalGameplayOverlay.Image[] _buttons;
    private readonly OriginalGameplayOverlay.Image _frame;
    private readonly OriginalGameplayOverlay.Image _vectorFrame;
    private OriginalGameplayOverlay.Image ActiveFrame => SimsBitmapFont.SharpTextEnabled ? _vectorFrame : _frame;
    private readonly OriginalGameplayOverlay.Image _unknown;
    private readonly OriginalGameplayOverlay.Image _previous;
    private readonly OriginalGameplayOverlay.Image _next;
    private readonly OriginalGameplayOverlay.Image[] _terrainModeIcons;
    private readonly OriginalGameplayOverlay.Image[] _terrainModePreviews;
    private readonly OriginalGameplayOverlay.Image _poolToolIcon;
    private readonly OriginalGameplayOverlay.Image _waterToolIcon;
    private readonly OriginalGameplayOverlay.Image _poolPopupPreview;
    private readonly OriginalGameplayOverlay.Image _waterPopupPreview;
    private readonly OriginalGameplayOverlay.Image[] _roofPitchButtons;
    private readonly OriginalGameplayOverlay.Image _roofPatternTemplate;
    private readonly OriginalGameplayOverlay.Image _roofPitchPreview;
    private readonly OriginalGameplayOverlay.Image _roofPatternFallbackPreview;
    private readonly OriginalGameplayOverlay.Image[] _roofShapeIcons;
    private readonly OriginalGameplayOverlay.Image[] _roofShapePreviews;
    private readonly OriginalGameplayOverlay.Image[] _foundationIcons;
    private readonly OriginalGameplayOverlay.Image[] _foundationPreviews;
    private readonly OriginalGameplayOverlay.Image _foundationTool;
    private readonly OriginalGameplayOverlay.Image[][] _foundationHeightButtons;
    private readonly OriginalGameplayOverlay.Image[] _foundationHeightPreviews;

    public int FoundationHeightIndex { get; set; } = 1;
    public int FoundationModeIndex { get; set; }
    public bool FoundationSteps => FoundationModeIndex == 1;
    public bool FoundationHouse => FoundationModeIndex == 2;
    public bool FoundationBasement => FoundationModeIndex == 3;
    private bool FoundationHeightless => FoundationSteps || FoundationBasement;
    public int FoundationHeight => SimsEngine.World.LotFoundation.HeightChoices[Math.Clamp(FoundationHeightIndex, 0, SimsEngine.World.LotFoundation.HeightChoices.Length - 1)];
    private readonly OriginalGameplayOverlay.Image[] _roofTrimIcons;
    private readonly OriginalGameplayOverlay.Image[] _roofTrimPreviews;
    private readonly OriginalGameplayOverlay.Image[] _historyIcons;
    private readonly OriginalUIStrings _strings;

    private List<OriginalGameplayOverlay.Image?> _icons = [];
    private List<OriginalGameplayOverlay.Image?> _previews = [];
    private readonly Dictionary<string, OriginalGameplayOverlay.Image> _priceTips = new(StringComparer.Ordinal);

    public CGPoint? HoveredPoint { get; private set; }
    public OriginalBuildObjectTool? ObjectTool { get; private set; }
    public BuyCatalogPage? ObjectPage { get; private set; }
    public BuildCatalogPage.CatalogKind Kind { get; private set; } = BuildCatalogPage.CatalogKind.Floor;
    public BuildCatalogPage? Page { get; private set; }
    public ushort? Selected { get; private set; }
    public uint? SelectedObjectGUID { get; private set; }
    public float SelectedRoofPitch { get; set; } = 0.66f;
    public int SelectedRoofAuto { get; set; }
    public (float Pitch, int? Edge)? SelectedRoofPiece { get; set; }
    public int SelectedRoofTrim { get; set; } = (int)SimsEngine.World.LotRoofPlan.DefaultTrim;
    public int SelectedRoofTrimColor { get; set; }
    public int RoofDrawShape { get; set; }
    public TerrainBrushMode? TerrainMode { get; private set; }

    public BuildCatalogPage.Item? SelectedItem =>
        Selected is { } selectedId
            ? Page?.Items.FirstOrDefault(item => item.Id == selectedId && item.Guid is null)
            : null;

    public void ClearTextCaches() => _priceTips.Clear();

    public OriginalBuildOverlay(GameContent content, UIDevice device, SimsBitmapFont font, OriginalUIStrings strings)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(strings);

        _device = device;
        _strings = strings;

        SimsBitmapFont loadedTooltipFont = font;
        try
        {
            loadedTooltipFont = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_07.ffn"));
        }
        catch
        {
        }
        _tooltipFont = loadedTooltipFont;

        OriginalGameplayOverlay.Image LoadBitmap(string path)
        {
            var pixels = new SimsBitmap(content.Read("UIGraphics/cpanel/" + path));
            return OriginalGameplayOverlay.CreateImage(device, pixels.Width, pixels.Height, pixels.Rgba, magenta: true);
        }

        OriginalGameplayOverlay.Image LoadVectorTool(string path, string vectorKey)
        {
            var pixels = new SimsBitmap(content.Read("UIGraphics/cpanel/" + path));
            if (SimsBitmapFont.SharpTextEnabled)
            {
                int w1x = Math.Max(1, pixels.Width / 4);
                int h1x = Math.Max(1, pixels.Height);
                if (SimsVectorUiKit.TryRenderBuildToolStrip(vectorKey, w1x, h1x, scale: 4) is { } vec)
                    return SimsVectorUiKit.ToOverlayImage(vec);
            }
            return OriginalGameplayOverlay.CreateImage(device, pixels.Width, pixels.Height, pixels.Rgba, magenta: true);
        }

        OriginalGameplayOverlay.Image LoadVectorPreview(string path, string vectorKey)
        {
            var pixels = new SimsBitmap(content.Read("UIGraphics/cpanel/" + path));
            if (SimsBitmapFont.SharpTextEnabled &&
                SimsVectorUiKit.TryRenderBuildPopupPreview(vectorKey, pixels.Width, pixels.Height, scale: 4) is { } vec)
            {
                return SimsVectorUiKit.ToOverlayImage(vec);
            }
            return OriginalGameplayOverlay.CreateImage(device, pixels.Width, pixels.Height, pixels.Rgba, magenta: true);
        }

        var targa = new SimsTarga(content.Read("UIGraphics/cpanel/Backgrounds/UniversalBack.tga"));
        _universal = OriginalGameplayOverlay.CreateImage(device, targa.Width, targa.Height, targa.Rgba);
        _patch = LoadBitmap("Backgrounds/BuildPatch.bmp");
        try { _vectorPatch = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderControlPanelModePatch(SimsVectorUiKit.ModePatchKind.Build, scale: 8)); } catch { _vectorPatch = _patch; }

        _buttons = new OriginalGameplayOverlay.Image[OriginalBuildLayout.Assets.Count];
        for (int i = 0; i < OriginalBuildLayout.Assets.Count; i++)
            _buttons[i] = LoadVectorTool("Buttons/ToolBtn" + OriginalBuildLayout.Assets[i] + ".bmp", OriginalBuildLayout.Assets[i]);

        _frame = LoadBitmap("Catalog/ThumbTemplate.bmp");
        _vectorFrame = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderThumbTemplateStrip(45, scale: 4));
        _unknown = LoadBitmap("CatalogUnknown.bmp");
        _previous = SimsBitmapFont.SharpTextEnabled
            ? SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderScrollArrowStrip(right: false, scale: 4))
            : LoadBitmap("Buttons/ScrollLeft.bmp");
        _next = SimsBitmapFont.SharpTextEnabled
            ? SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderScrollArrowStrip(right: true, scale: 4))
            : LoadBitmap("Buttons/ScrollRight.bmp");

        _terrainModeIcons =
        [
            LoadVectorTool("Build/TerrainDownIcon.BMP", "TerrainDownIcon"),
            LoadVectorTool("Build/TerrainLevelIcon.BMP", "TerrainLevelIcon"),
            LoadVectorTool("Build/TerrainUpIcon.BMP", "TerrainUpIcon"),
            LoadVectorTool("HDBuild/TerrainGrassIcon.BMP", "TerrainGrassIcon")
        ];
        _terrainModePreviews =
        [
            LoadVectorPreview("Build/PopupTerrainDown.bmp", "PopupTerrainDown"),
            LoadVectorPreview("Build/PopupTerrainLevel.bmp", "PopupTerrainLevel"),
            LoadVectorPreview("Build/PopupTerrainUp.BMP", "PopupTerrainUp"),
            LoadVectorPreview("HDBuild/popupGrass.bmp", "popupGrass")
        ];

        _poolToolIcon = LoadBitmap("Build/PoolToolIcon.bmp");
        _waterToolIcon = LoadBitmap("HDBuild/WaterToolIcon.bmp");
        _poolPopupPreview = LoadBitmap("Build/PopupPool.BMP");
        _waterPopupPreview = LoadBitmap("HDBuild/PopupWaterTool.bmp");

        _roofPitchButtons =
        [
            LoadVectorTool("Build/roofflat.bmp", "roofflat"),
            LoadVectorTool("Build/roofshallow.bmp", "roofshallow"),
            LoadVectorTool("Build/roofmedium.bmp", "roofmedium"),
            LoadVectorTool("Build/roofsteep.bmp", "roofsteep")
        ];
        _roofPatternTemplate = LoadBitmap("Build/roofpatterntemplate.bmp");
        _roofPitchPreview = LoadVectorPreview("Build/popuproofpitch.bmp", "popuproofpitch");
        _roofPatternFallbackPreview = LoadBitmap("Build/popuproofpattern.bmp");
        var roofShapeKinds = Enum.GetValues<RoofShapeIconArt.Kind>();
        _roofShapeIcons = roofShapeKinds.Select(kind => SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.Render(kind, 36, 36))).ToArray();
        _roofShapePreviews = roofShapeKinds.Select(kind => SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.Render(kind, 96, 80))).ToArray();
        _foundationIcons =
        [
            SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.RenderFoundation(false, 36, 36)),
            SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.RenderFoundation(true, 36, 36)),
            SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.RenderRaisedHouse(36, 36)),
            SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.RenderBasement(36, 36)),
        ];
        _foundationPreviews =
        [
            SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.RenderFoundation(false, 96, 80)),
            SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.RenderFoundation(true, 96, 80)),
            SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.RenderRaisedHouse(96, 80)),
            SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.RenderBasement(96, 80)),
        ];
        var toolFrame = new CGSize(40, 40);
        _foundationTool = SimsVectorUiKit.ToOverlayImage(SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_foundation",
            SvgIconRenderer.IconTheme.OptionsButton, (int)toolFrame.Width, (int)toolFrame.Height, scale: 4));
        _foundationHeightButtons = [.. SimsEngine.World.LotFoundation.HeightChoices.Select(units => Enum.GetValues<RoofShapeIconArt.ButtonState>()
            .Select(state => SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.RenderFoundationHeightButton(units, state, 36, 36))).ToArray())];
        _foundationHeightPreviews = [.. SimsEngine.World.LotFoundation.HeightChoices.Select(units =>
            SimsVectorUiKit.ToOverlayImage(RoofShapeIconArt.RenderFoundationHeight(units, 96, 80)))];
        SimsEngine.World.RoofTrimColor?[] trimChoices = [null, SimsEngine.World.RoofTrimColor.Matching, SimsEngine.World.RoofTrimColor.White];
        OriginalGameplayOverlay.Image[] TrimArt(int width, int height) => trimChoices.Select(choice => SimsVectorUiKit.ToOverlayImage(choice is { } color
            ? RoofShapeIconArt.RenderTrim(SimsEngine.World.LotRoofPlan.DefaultTrim, color, width, height)
            : RoofShapeIconArt.RenderTrim(SimsEngine.World.RoofTrim.None, SimsEngine.World.RoofTrimColor.Matching, width, height))).ToArray();
        _roofTrimIcons = TrimArt(36, 36);
        _roofTrimPreviews = TrimArt(96, 80);

        _historyIcons =
        [
            LoadVectorTool("Buttons/Undo.bmp", "Undo"),
            LoadVectorTool("Buttons/Redo.bmp", "Redo")
        ];
        try { _vectorUniversal = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderFittedPanel("universalback", scale: 8)); } catch { _vectorUniversal = _universal; }
    }

    private static HashSet<int> BuildEnabledTools()
    {
        var set = new HashSet<int> { 0, 7, 3, 2, 1, 10 };
        foreach (var tool in OriginalBuildObjectToolExtensions.AllCases)
            set.Add(tool.ButtonIndex());
        return set;
    }

    public void Hover(CGPoint? point) => HoveredPoint = point;

    // Conta-gotas ligado (fica ciano no painel).
    public bool EyedropperActive { get; set; }

    public CGRect EyedropperRect(CGSize canvas) => OriginalBuildLayout.EyedropperControl(canvas, _historyIcons[0].Size);

    public void ClearHover() => HoveredPoint = null;

    public void Clear()
    {
        Page = null;
        ObjectPage = null;
        _icons = [];
        _previews = [];
        Selected = null;
        SelectedObjectGUID = null;
    }

    public void ChangeKind(BuildCatalogPage.CatalogKind kind)
    {
        Clear();
        ObjectTool = null;
        TerrainMode = null;
        Kind = kind;
    }

    public void ChangeTerrainMode(TerrainBrushMode mode)
    {
        Clear();
        ObjectTool = null;
        TerrainMode = mode;
    }

    public void ChangeObjectTool(OriginalBuildObjectTool tool)
    {
        Clear();
        TerrainMode = null;
        ObjectTool = tool;
    }

    public void CancelSelection()
    {
        Selected = null;
        SelectedObjectGUID = null;
    }

    public void Choose(ushort id)
    {
        if (Page?.Items.Any(item => item.Id == id && item.Guid is null) == true)
        {
            Selected = id;
            SelectedObjectGUID = null;
        }
    }

    public void ChooseObject(uint guid, int? budget = null)
    {
        _ = budget;
        bool inPage = Page?.Items.Any(item => item.Guid == guid) == true;
        bool inObjectPage = ObjectPage?.Items.Any(item => item.Guid == guid) == true;
        if (!inPage && !inObjectPage)
            return;

        Selected = null;
        SelectedObjectGUID = guid;
    }

    public void Update(BuildCatalogPage page, string root)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(root);

        page.Validate();
        Kind = page.Kind;
        ObjectTool = null;
        TerrainMode = null;
        ObjectPage = null;

        string resolvedRoot = PackContentPaths.ResolveSymlinksInPath(Path.GetFullPath(root));
        var icons = new List<OriginalGameplayOverlay.Image?>(page.Items.Count);
        var previews = new List<OriginalGameplayOverlay.Image?>(page.Items.Count);

        foreach (var item in page.Items)
        {
            if (item.Guid is null && item.Icon is { } frameSpec && (frameSpec.Columns is < 1 or > 4 || frameSpec.Rows != 1))
                throw new ContentError("Invalid build thumbnail frames");

            icons.Add(LoadThumbnail(
                item.Icon,
                resolvedRoot,
                "Build thumbnail escapes scene directory or exceeds size limit",
                "Invalid build thumbnail dimensions"));
            previews.Add(LoadThumbnail(
                item.Preview,
                resolvedRoot,
                "Build thumbnail escapes scene directory or exceeds size limit",
                "Invalid build thumbnail dimensions"));
        }

        Page = page;
        _icons = icons;
        _previews = previews;

        if (Selected is { } selId && !page.Items.Any(item => item.Id == selId && item.Guid is null))
            Selected = null;
        if (Kind == BuildCatalogPage.CatalogKind.Foundation && Selected is null && page.Items.Count > 0)
            Selected = page.Items.FirstOrDefault(item => item.Id == SimsEngine.World.LotFoundation.DefaultPattern)?.Id ?? page.Items[0].Id;
        if (SelectedObjectGUID is { } selGuid && !page.Items.Any(item => item.Guid == selGuid))
            SelectedObjectGUID = null;
        if (Kind == BuildCatalogPage.CatalogKind.WallStyle && Selected is null && SelectedObjectGUID is null
            && page.Items.FirstOrDefault(item => item.Guid is null && item.Id == 1) is { } wall)
            Selected = wall.Id;
    }

    public void UpdateObjects(BuyCatalogPage page, string root)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(root);

        page.Validate(buildObjects: true);
        var tool = OriginalBuildObjectToolExtensions.CatalogTool(page.Category)
            ?? throw new ContentError("Unknown build object category");
        var (icons, previews) = LoadObjectThumbnails(page, root);
        Clear();
        ObjectTool = tool;
        ObjectPage = page;
        _icons = icons;
        _previews = previews;
    }

    public void UpdateDormerWindows(BuyCatalogPage page, string root)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(root);

        page.Validate(buildObjects: true);
        var (icons, previews) = LoadObjectThumbnails(page, root);
        Page = null;
        Selected = null;
        ObjectPage = page;
        _icons = icons;
        _previews = previews;
    }

    private uint? _dormerWindow;

    public uint? DormerWindow => ShowsRoofPanel && ObjectPage is not null ? _dormerWindow : null;

    public void ChooseDormerWindow(uint guid) =>
        _dormerWindow = _dormerWindow == guid ? null : guid;

    private (List<OriginalGameplayOverlay.Image?> Icons, List<OriginalGameplayOverlay.Image?> Previews) LoadObjectThumbnails(
        BuyCatalogPage page, string root)
    {
        string resolvedRoot = PackContentPaths.ResolveSymlinksInPath(Path.GetFullPath(root));
        var icons = new List<OriginalGameplayOverlay.Image?>(page.Items.Count);
        var previews = new List<OriginalGameplayOverlay.Image?>(page.Items.Count);

        foreach (var item in page.Items)
        {
            icons.Add(LoadThumbnail(
                item.Icon,
                resolvedRoot,
                "Build object thumbnail escapes scene directory or exceeds size limit",
                "Invalid build object thumbnail dimensions"));
            previews.Add(LoadThumbnail(
                item.Preview,
                resolvedRoot,
                "Build object thumbnail escapes scene directory or exceeds size limit",
                "Invalid build object thumbnail dimensions"));
        }

        return (icons, previews);
    }

    private OriginalGameplayOverlay.Image? LoadThumbnail(
        GameplayPanelState.Image? image,
        string resolvedRoot,
        string escapeMessage,
        string dimensionMessage)
    {
        if (image is null)
            return null;

        string? safeFile = ResolveRootFile(resolvedRoot, image.File);
        if (safeFile is null)
            throw new ContentError(escapeMessage);

        var fileInfo = new FileInfo(safeFile);
        if (!fileInfo.Exists || fileInfo.Length > 4L * 1024 * 1024)
            throw new ContentError(escapeMessage);

        if (image.Columns <= 0 || image.Rows <= 0)
            throw new ContentError(dimensionMessage);

        var bitmap = new SimsBitmap(File.ReadAllBytes(safeFile));
        if (bitmap.Width <= 0 || bitmap.Height <= 0
            || bitmap.Width > 512 || bitmap.Height > 512
            || bitmap.Width % image.Columns != 0 || bitmap.Height % image.Rows != 0)
        {
            throw new ContentError(dimensionMessage);
        }

        return OriginalGameplayOverlay.CreateImage(
            _device,
            bitmap.Width,
            bitmap.Height,
            bitmap.Rgba,
            magenta: !bitmap.HasAlpha,
            decontaminateEdges: bitmap.HasAlpha);
    }

    private static string? ResolveRootFile(string resolvedRoot, string file)
    {
        if (string.IsNullOrEmpty(file)
            || file.IndexOfAny(['/', '\\', ':', '\0']) >= 0
            || file is "." or ".."
            || !string.Equals(file, Path.GetFileName(file), StringComparison.Ordinal))
        {
            return null;
        }

        string candidate = Path.Combine(resolvedRoot, file);
        if (PackContentPaths.IsSymbolicLink(candidate))
            return null;

        string resolvedFile = PackContentPaths.ResolveSymlinksInPath(candidate);
        string? parent = Path.GetDirectoryName(resolvedFile);
        if (parent is null)
            return null;

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(
                PackContentPaths.TrimTrailingSeparator(parent),
                PackContentPaths.TrimTrailingSeparator(resolvedRoot),
                comparison)
            ? resolvedFile
            : null;
    }

    public static int RoofColumns(CGSize canvas)
    {
        if (!double.IsFinite(canvas.Width))
            return 1;
        return Math.Clamp((int)(Math.Max(0.0, canvas.Width - RoofShapeStartX - RoofShapeBlockWidth - RoofPatternGap - 20.0) / 45.0), 1, 32);
    }

    public static int RoofCapacity(CGSize canvas) => RoofColumns(canvas) * 2;

    private static double RoofGridStartX(CGSize canvas, out int cols)
    {
        cols = RoofColumns(canvas);
        double startX = RoofShapeStartX + RoofShapeBlockWidth + RoofPatternGap;
        if (!double.IsFinite(canvas.Width))
            return startX;
        double slack = Math.Max(0.0, canvas.Width - startX - 20.0 - cols * 45.0);
        return startX + Math.Floor(slack * 0.5);
    }

    public static CGRect RoofShapeTile(int index, CGSize canvas)
    {
        bool draws = index >= AutoRoofCount;
        return new CGRect(RoofShapeStartX + (draws ? index - AutoRoofCount : index) * 45, (int)canvas.Height - 94 + (draws ? 0 : 45), 45, 45);
    }

    private static CGRect RoofTrimTile(CGSize canvas) =>
        new(RoofShapeStartX + AutoRoofCount * 45, (int)canvas.Height - 94 + 45, 45, 45);

    public int SelectedRoofTrimChoice => SelectedRoofPiece is { Edge: { } edge } ? edge
        : SelectedRoofTrim == 0 ? 0 : Math.Clamp(SelectedRoofTrimColor, 0, 1) + 1;

    private bool IsRoofShapeChosen(int index) =>
        index < AutoRoofCount ? SelectedRoofAuto == index : RoofDrawShape == index - AutoRoofCount;

    public static CGRect RoofThumbnail(int index, CGSize canvas)
    {
        double startX = RoofGridStartX(canvas, out int cols);
        return new CGRect(startX + (index % cols) * 45, (int)canvas.Height - 94 + (index / cols) * 45, 45, 45);
    }

    private bool ShowsRoofPanel => ObjectTool is null && TerrainMode is null && Kind == BuildCatalogPage.CatalogKind.Roof;

    private bool ShowsFoundationPanel => ObjectTool is null && TerrainMode is null && Kind == BuildCatalogPage.CatalogKind.Foundation;

    public int VisibleCapacity(CGSize canvas) =>
        ShowsRoofPanel ? RoofCapacity(canvas)
        : ShowsFoundationPanel ? FoundationColumns(canvas) * 2
        : OriginalBuildLayout.Capacity(canvas);

    public CGRect ItemThumbnail(int index, CGSize canvas) =>
        ShowsRoofPanel ? RoofThumbnail(index, canvas)
        : ShowsFoundationPanel ? FoundationThumbnail(index, canvas)
        : OriginalBuildLayout.Thumbnail(index, canvas);

    private static double FoundationGridLeft => FoundationPanelX + FoundationTileColumns * 45 + RoofPatternGap + 14;

    private static int FoundationColumns(CGSize canvas) =>
        !double.IsFinite(canvas.Width) ? 1 : Math.Clamp((int)(Math.Max(0.0, canvas.Width - FoundationGridLeft - 20.0) / 45.0), 1, 32);

    private static double FoundationGridStartX(CGSize canvas, out int cols)
    {
        cols = FoundationColumns(canvas);
        if (!double.IsFinite(canvas.Width)) return FoundationGridLeft;
        double slack = Math.Max(0.0, canvas.Width - FoundationGridLeft - 20.0 - cols * 45.0);
        return FoundationGridLeft + Math.Floor(slack * 0.5);
    }

    private static CGRect FoundationThumbnail(int index, CGSize canvas)
    {
        double startX = FoundationGridStartX(canvas, out int cols);
        return new CGRect(startX + (index % cols) * 45, (int)canvas.Height - 95 + (index / cols) * 45, 45, 45);
    }

    private static CGRect FoundationHeightButton(int index, CGSize canvas) =>
        new(FoundationPanelX + index * 45, (int)canvas.Height - 50, 45, 45);

    private static CGRect FoundationModeTile(int index, CGSize canvas) =>
        new(FoundationPanelX + index * 45, (int)canvas.Height - 95, 45, 45);

    private CGRect FoundationToolRect(CGSize canvas) =>
        new CGRect(OriginalBuildLayout.FoundationPosition, new CGSize(_foundationTool.Size.Width / 4.0, _foundationTool.Size.Height))
            .OffsetBy(0, canvas.Height - 100);

    private List<(string Label, CGRect Rect)> ToolControls(CGSize canvas)
    {
        (int Index, string Fallback)[] fixedTools =
        [
            (0, "Terrain"),
            (1, "Water"),
            (7, "Floor patterns"),
            (3, "Wallpaper patterns"),
            (2, "Walls and fences"),
            (10, "Roof")
        ];

        var result = new List<(string Label, CGRect Rect)>(fixedTools.Length + OriginalBuildObjectToolExtensions.AllCases.Count);
        foreach (var (index, fallback) in fixedTools)
            result.Add((_strings.BuildToolTip(index, fallback), ToolRect(index, canvas)));

        foreach (var tool in OriginalBuildObjectToolExtensions.AllCases)
            result.Add((_strings.BuildToolTip(tool.ButtonIndex(), tool.Label()), ToolRect(tool.ButtonIndex(), canvas)));

        result.Add(("Foundation", FoundationToolRect(canvas)));
        return result;
    }

    private string RoofPitchTip(int index) => index switch
    {
        0 => _strings.RoofString(12, "Flat Roof"),
        1 => _strings.RoofString(1, "Shallow Roof Pitch"),
        2 => _strings.RoofString(3, "Medium Roof Pitch"),
        _ => _strings.RoofString(5, "Steep Roof Pitch")
    };

    public (string Text, CGRect Rect)? ToolTipAt(CGPoint point, CGSize canvas, bool canUndo = false, bool canRedo = false)
    {
        static (string Text, CGRect Rect)? NonEmpty(string text, CGRect rect) =>
            string.IsNullOrWhiteSpace(text) ? null : (text, rect);

        foreach (var control in ToolControls(canvas))
        {
            if (Contains(control.Rect, point))
                return NonEmpty(control.Label, control.Rect);
        }

        var undoRect = OriginalBuildLayout.HistoryControl(0, canvas, _historyIcons[0].Size);
        if (canUndo && Contains(undoRect, point))
            return NonEmpty(_strings.BuildToolTip(12, "Undo Last"), undoRect);

        var redoRect = OriginalBuildLayout.HistoryControl(1, canvas, _historyIcons[1].Size);
        if (canRedo && Contains(redoRect, point))
            return NonEmpty(_strings.BuildToolTip(13, "Redo Last"), redoRect);

        var eyedropperRect = EyedropperRect(canvas);
        if (Contains(eyedropperRect, point))
            return NonEmpty("Eyedropper (E)", eyedropperRect);

        if (ShowsRoofPanel)
        {
            for (int i = 0; i < 4; i++)
            {
                var pitchRect = RoofPitchControl(i, canvas);
                if (Contains(pitchRect, point))
                    return NonEmpty(RoofPitchTip(i), pitchRect);
            }
        }

        int capacity = VisibleCapacity(canvas);
        bool canPrev = (ObjectPage?.Offset ?? Page?.Offset ?? 0) > 0 && TerrainMode is null;
        bool canNext = (ObjectPage?.NextOffset(capacity) ?? Page?.NextOffset(capacity)) is not null && TerrainMode is null;

        var prevRect = ArrowRect(false, canvas);
        if (canPrev && Contains(prevRect, point))
            return NonEmpty(_strings.BuildToolTip(14, "Previous Page"), prevRect);

        var nextRect = ArrowRect(true, canvas);
        if (canNext && Contains(nextRect, point))
            return NonEmpty(_strings.BuildToolTip(15, "Next Page"), nextRect);

        return null;
    }

    private CGRect ArrowRect(bool forward, CGSize canvas)
    {
        var image = forward ? _next : _previous;
        var size = new CGSize(image.Size.Width / 4.0, image.Size.Height);
        if (ShowsFoundationPanel)
        {
            double startX = FoundationGridStartX(canvas, out int cols);
            double zoneX = forward ? startX + cols * 45.0 : startX - 20.0;
            return new CGRect(zoneX + (20.0 - size.Width) / 2.0, canvas.Height - 50 - size.Height / 2.0, size.Width, size.Height);
        }
        if (ShowsRoofPanel)
        {
            double startX = RoofGridStartX(canvas, out int cols);
            double zoneX = forward ? startX + cols * 45.0 : startX - 20.0;
            return new CGRect(zoneX + (20.0 - size.Width) / 2.0, canvas.Height - 50 - size.Height / 2.0, size.Width, size.Height);
        }
        return OriginalBuildLayout.Arrow(forward, size, canvas);
    }

    private CGRect RoofPitchControl(int index, CGSize canvas)
    {
        double[] yOffsets = [71, 50, 30, 1];
        var image = _roofPitchButtons[index];
        var size = new CGSize(image.Size.Width / 4.0, image.Size.Height);
        return new CGRect(RoofPitchX, canvas.Height - 95 + yOffsets[index], size.Width, size.Height);
    }

    private bool IsRoofPitchSelected(int index)
    {
        var pitch = SelectedRoofPiece?.Pitch ?? SelectedRoofPitch;
        return index switch
        {
            0 => pitch < 0.2f,
            1 => MathF.Abs(pitch - 0.4f) < 0.1f,
            2 => MathF.Abs(pitch - 0.6f) < 0.1f,
            _ => pitch > 0.8f
        };
    }

    private CGRect ToolRect(int index, CGSize canvas) =>
        new CGRect(
                OriginalBuildLayout.Positions[index],
                new CGSize(_buttons[index].Size.Width / 4.0, _buttons[index].Size.Height))
            .OffsetBy(0, canvas.Height - 100);

    public List<(string Label, CGRect Rect)> Controls(CGSize canvas)
    {
        (int Index, string Fallback)[] fixedTools =
        [
            (0, "Terrain"),
            (1, "Water"),
            (7, "Floor patterns"),
            (3, "Wallpaper patterns"),
            (2, "Walls and fences"),
            (10, "Roof")
        ];

        var result = new List<(string Label, CGRect Rect)>();
        foreach (var (index, fallback) in fixedTools)
            result.Add((fallback, ToolRect(index, canvas)));

        foreach (var tool in OriginalBuildObjectToolExtensions.AllCases)
            result.Add((tool.Label(), ToolRect(tool.ButtonIndex(), canvas)));

        foreach (var item in ToolControls(canvas))
        {
            if (!result.Any(existing => existing.Label == item.Label && existing.Rect == item.Rect))
                result.Add(item);
        }

        result.Add(("Foundation tool", FoundationToolRect(canvas)));
        if (ShowsFoundationPanel)
        {
            for (int i = 0; i < SimsSimulation.SpecialBuildCatalogPage.FoundationHeights.Length; i++)
                result.Add((SimsSimulation.SpecialBuildCatalogPage.FoundationHeights[i].Name, FoundationHeightButton(i, canvas)));
            for (int i = 0; i < SimsSimulation.SpecialBuildCatalogPage.FoundationModes.Length; i++)
                result.Add((SimsSimulation.SpecialBuildCatalogPage.FoundationModes[i].Name + " mode", FoundationModeTile(i, canvas)));
        }
        result.Add(("Undo construction", OriginalBuildLayout.HistoryControl(0, canvas, _historyIcons[0].Size)));
        result.Add(("Redo construction", OriginalBuildLayout.HistoryControl(1, canvas, _historyIcons[1].Size)));
        result.Add(("Eyedropper", EyedropperRect(canvas)));

        if (ShowsRoofPanel)
        {
            for (int i = 0; i < RoofPitchValues.Length; i++)
            {
                result.Add((
                    "Roof pitch " + RoofPitchValues[i].ToString("0.0", CultureInfo.InvariantCulture),
                    RoofPitchControl(i, canvas)));
            }
            for (int i = 0; i < RoofShapeText.Length; i++)
                result.Add((RoofShapeText[i].Title, RoofShapeTile(i, canvas)));
            result.Add(("Roof trim", RoofTrimTile(canvas)));
        }

        int capacity = VisibleCapacity(canvas);
        if (TerrainMode is not null)
        {
            for (int i = 0; i < TerrainModes.Length; i++)
                result.Add((TerrainModes[i].Label, OriginalBuildLayout.Thumbnail(i, canvas)));
        }
        else if (ObjectPage is { } objPage)
        {
            int count = Math.Min(objPage.Items.Count, capacity);
            for (int i = 0; i < count; i++)
            {
                var item = objPage.Items[i];
                result.Add((item.Name + " — §" + item.Price, ItemThumbnail(i, canvas)));
            }
            if (objPage.Offset > 0)
                result.Add(("Previous build catalog page", ArrowRect(false, canvas)));
            if (objPage.NextOffset(capacity) is not null)
                result.Add(("Next build catalog page", ArrowRect(true, canvas)));
        }
        else if (Page is { } currentPage)
        {
            int count = Math.Min(currentPage.Items.Count, capacity);
            for (int i = 0; i < count; i++)
            {
                var item = currentPage.Items[i];
                result.Add((item.Name + " — §" + item.Price, ItemThumbnail(i, canvas)));
            }
            if (currentPage.Offset > 0)
                result.Add(("Previous build catalog page", ArrowRect(false, canvas)));
            if (currentPage.NextOffset(capacity) is not null)
                result.Add(("Next build catalog page", ArrowRect(true, canvas)));
        }

        return result;
    }

    public Action? ActionAt(CGPoint point, CGSize canvas)
    {
        foreach (var objectTool in OriginalBuildObjectToolExtensions.AllCases)
        {
            if (Contains(ToolRect(objectTool.ButtonIndex(), canvas), point))
                return new Action.ObjectTool(objectTool);
        }

        if (Contains(ToolRect(0, canvas), point)) return Action.Terrain.Instance;
        if (Contains(ToolRect(10, canvas), point)) return new Action.Kind(BuildCatalogPage.CatalogKind.Roof);
        if (Contains(ToolRect(1, canvas), point)) return new Action.Kind(BuildCatalogPage.CatalogKind.Water);
        if (Contains(ToolRect(2, canvas), point)) return new Action.Kind(BuildCatalogPage.CatalogKind.WallStyle);
        if (Contains(ToolRect(7, canvas), point)) return new Action.Kind(BuildCatalogPage.CatalogKind.Floor);
        if (Contains(ToolRect(3, canvas), point)) return new Action.Kind(BuildCatalogPage.CatalogKind.Wall);
        if (Contains(FoundationToolRect(canvas), point)) return new Action.Kind(BuildCatalogPage.CatalogKind.Foundation);

        if (ShowsFoundationPanel)
        {
            for (int i = 0; i < SimsSimulation.SpecialBuildCatalogPage.FoundationHeights.Length; i++)
                if (!FoundationHeightless && Contains(FoundationHeightButton(i, canvas), point))
                    return new Action.FoundationHeight(i);
            for (int i = 0; i < SimsSimulation.SpecialBuildCatalogPage.FoundationModes.Length; i++)
                if (Contains(FoundationModeTile(i, canvas), point))
                    return new Action.FoundationMode(i);
        }

        if (Contains(OriginalBuildLayout.HistoryControl(0, canvas, _historyIcons[0].Size), point))
            return new Action.History(ConstructionHistoryAction.Undo);
        if (Contains(OriginalBuildLayout.HistoryControl(1, canvas, _historyIcons[1].Size), point))
            return new Action.History(ConstructionHistoryAction.Redo);
        if (Contains(EyedropperRect(canvas), point))
            return Action.Eyedropper.Instance;

        if (ShowsRoofPanel)
        {
            for (int i = 0; i < 4; i++)
            {
                if (Contains(RoofPitchControl(i, canvas), point))
                    return new Action.RoofPitch(RoofPitchValues[i]);
            }
            for (int i = 0; i < RoofShapeText.Length; i++)
            {
                if (!Contains(RoofShapeTile(i, canvas), point))
                    continue;
                return i < AutoRoofCount ? new Action.RoofAuto(i) : new Action.RoofDraw(i - AutoRoofCount);
            }
            if (Contains(RoofTrimTile(canvas), point))
                return new Action.RoofTrim((SelectedRoofTrimChoice + 1) % RoofTrimText.Length);
        }

        int capacity = VisibleCapacity(canvas);
        if (TerrainMode is not null)
        {
            for (int i = 0; i < TerrainModes.Length; i++)
            {
                if (Contains(OriginalBuildLayout.Thumbnail(i, canvas), point))
                    return new Action.TerrainMode(TerrainModes[i].Mode);
            }
        }
        else if (ObjectPage is { } objPage)
        {
            if (objPage.Offset > 0 && Contains(ArrowRect(false, canvas), point))
                return new Action.Page(Math.Max(0, objPage.Offset - capacity));
            if (objPage.NextOffset(capacity) is { } nextOffset && Contains(ArrowRect(true, canvas), point))
                return new Action.Page(nextOffset);

            int count = Math.Min(objPage.Items.Count, capacity);
            for (int i = 0; i < count; i++)
            {
                if (Contains(ItemThumbnail(i, canvas), point))
                    return new Action.SelectObject(objPage.Items[i].Guid);
            }
        }
        else if (Page is { } currentPage)
        {
            if (currentPage.Offset > 0 && Contains(ArrowRect(false, canvas), point))
                return new Action.Page(Math.Max(0, currentPage.Offset - capacity));
            if (currentPage.NextOffset(capacity) is { } nextOffset && Contains(ArrowRect(true, canvas), point))
                return new Action.Page(nextOffset);

            int count = Math.Min(currentPage.Items.Count, capacity);
            for (int i = 0; i < count; i++)
            {
                if (Contains(ItemThumbnail(i, canvas), point))
                {
                    var item = currentPage.Items[i];
                    return item.Guid is { } guid ? new Action.SelectObject(guid) : new Action.Select(item.Id);
                }
            }
        }

        return null;
    }

    public static OriginalGameplayOverlay.Part Icon(
        OriginalGameplayOverlay.Image? image,
        GameplayPanelState.Image? iconSpec,
        OriginalGameplayOverlay.Image unknown,
        bool highlighted = false)
    {
        int columns = image is null ? 2 : iconSpec?.Columns ?? 1;
        int rows = image is null ? 1 : iconSpec?.Rows ?? 1;
        columns = Math.Max(1, columns);
        rows = Math.Max(1, rows);

        var chosen = image ?? unknown;
        var size = new CGSize(chosen.Size.Width / columns, chosen.Size.Height / rows);
        float col = columns > 1 && highlighted ? 1f : 0f;
        return new OriginalGameplayOverlay.Part(
            chosen,
            new CGRect(CGPoint.Zero, size),
            new Vector4(col / columns, 0f, 1f / columns, 1f / rows));
    }

    public static OriginalGameplayOverlay.Part Fit(OriginalGameplayOverlay.Part icon, CGRect rect)
    {
        var size = icon.Rect.Size;
        if (size.Width <= 0 || size.Height <= 0)
            return new OriginalGameplayOverlay.Part(icon.Image, rect, icon.UV);

        double scale = Math.Min(1.0, Math.Min(OriginalBuildLayout.ThumbnailInner / size.Width, OriginalBuildLayout.ThumbnailInner / size.Height));
        double w = Math.Max(1.0, Math.Floor(size.Width * scale));
        double h = Math.Max(1.0, Math.Floor(size.Height * scale));
        return new OriginalGameplayOverlay.Part(
            icon.Image,
            new CGRect(rect.MinX + Math.Floor((rect.Width - w) / 2.0), rect.MinY + Math.Floor((rect.Height - h) / 2.0), w, h),
            icon.UV);
    }

    private OriginalGameplayOverlay.Part IconAt(int index, GameplayPanelState.Image? iconSpec, bool highlighted = false) =>
        Icon(index >= 0 && index < _icons.Count ? _icons[index] : null, iconSpec, _unknown, highlighted);

    private OriginalGameplayOverlay.Image? PriceTooltip(int price, bool unaffordable)
    {
        string key = $"{price}:{(unaffordable ? 1 : 0)}";
        if (_priceTips.TryGetValue(key, out var cached))
            return cached;

        try
        {
            string label = "§" + OriginalGameplayOverlay.Grouped(price);
            (byte R, byte G, byte B) color = unaffordable ? ((byte)255, (byte)0, (byte)0) : ((byte)0, (byte)0, (byte)0);
            var image = OriginalGameplayOverlay.CreateImage(_device, PlacementTooltip.RasterizeBoxHiDpi(label, _tooltipFont, color));
            _priceTips[key] = image;
            return image;
        }
        catch
        {
            return null;
        }
    }

    public (OriginalCatalogPopup.Item Item, OriginalGameplayOverlay.Part Icon, double AnchorMidX)? PopupAt(CGPoint point, CGSize canvas)
    {
        if (TerrainMode is not null)
        {
            for (int i = 0; i < TerrainModes.Length; i++)
            {
                var thumbRect = OriginalBuildLayout.Thumbnail(i, canvas);
                if (!Contains(thumbRect, point))
                    continue;

                var mode = TerrainModes[i].Mode;
                var info = _strings.TerrainCatalogItem(mode);
                var preview = _terrainModePreviews[i];
                return (
                    new OriginalCatalogPopup.Item(info.Name, info.Price, info.Description, []),
                    new OriginalGameplayOverlay.Part(preview, new CGRect(CGPoint.Zero, preview.Size)),
                    thumbRect.MidX);
            }
            return null;
        }

        int capacity = VisibleCapacity(canvas);
        (OriginalCatalogPopup.Item Item, OriginalGameplayOverlay.Part Icon, double AnchorMidX)? ObjectPopup(BuyCatalogPage objPage)
        {
            int count = Math.Min(objPage.Items.Count, capacity);
            for (int i = 0; i < count; i++)
            {
                var thumbRect = ItemThumbnail(i, canvas);
                if (!Contains(thumbRect, point))
                    continue;

                var item = objPage.Items[i];
                var preview = i < _previews.Count ? _previews[i] : null;
                var icon = i < _icons.Count ? _icons[i] : null;
                return (
                    new OriginalCatalogPopup.Item(item.Name, item.Price, item.Description, item.Ratings ?? []),
                    Icon(preview ?? icon, preview is null ? item.Icon : item.Preview, _unknown),
                    thumbRect.MidX);
            }
            return null;
        }

        if (ObjectPage is { } objectPage && !ShowsRoofPanel)
            return ObjectPopup(objectPage);

        if (ShowsFoundationPanel)
        {
            for (int i = 0; i < SimsSimulation.SpecialBuildCatalogPage.FoundationHeights.Length; i++)
            {
                var heightRect = FoundationHeightButton(i, canvas);
                if (!Contains(heightRect, point))
                    continue;
                var (title, desc) = SimsSimulation.SpecialBuildCatalogPage.FoundationHeights[i];
                var preview = _foundationHeightPreviews[i];
                return (new OriginalCatalogPopup.Item(title, 0, desc, []),
                    new OriginalGameplayOverlay.Part(preview, new CGRect(CGPoint.Zero, preview.Size)), heightRect.MidX);
            }
            for (int i = 0; i < SimsSimulation.SpecialBuildCatalogPage.FoundationModes.Length; i++)
            {
                var modeRect = FoundationModeTile(i, canvas);
                if (!Contains(modeRect, point))
                    continue;
                var (title, desc, price) = SimsSimulation.SpecialBuildCatalogPage.FoundationModes[i];
                var preview = _foundationPreviews[i];
                return (new OriginalCatalogPopup.Item(title, price, desc, []),
                    new OriginalGameplayOverlay.Part(preview, new CGRect(CGPoint.Zero, preview.Size)), modeRect.MidX);
            }
        }

        if (ShowsRoofPanel)
        {
            for (int i = 0; i < 4; i++)
            {
                var pitchRect = RoofPitchControl(i, canvas);
                if (Contains(pitchRect, point))
                {
                    string title = _strings.RoofString(14, "Roof Pitch");
                    string desc = _strings.RoofString(15, string.Empty);
                    return (
                        new OriginalCatalogPopup.Item(title, 0, desc, []),
                        new OriginalGameplayOverlay.Part(_roofPitchPreview, new CGRect(CGPoint.Zero, _roofPitchPreview.Size)),
                        pitchRect.MidX);
                }
            }

            for (int i = 0; i < RoofShapeText.Length; i++)
            {
                var shapeRect = RoofShapeTile(i, canvas);
                if (!Contains(shapeRect, point))
                    continue;
                var preview = _roofShapePreviews[i];
                return (
                    new OriginalCatalogPopup.Item(RoofShapeText[i].Title, 0, RoofShapeText[i].Description, []),
                    new OriginalGameplayOverlay.Part(preview, new CGRect(CGPoint.Zero, preview.Size)),
                    shapeRect.MidX);
            }

            var trimRect = RoofTrimTile(canvas);
            if (Contains(trimRect, point))
            {
                int trim = SelectedRoofTrimChoice;
                var preview = _roofTrimPreviews[trim];
                return (
                    new OriginalCatalogPopup.Item(RoofTrimText[trim].Title, 0, RoofTrimText[trim].Description + " Click to change the trim.", []),
                    new OriginalGameplayOverlay.Part(preview, new CGRect(CGPoint.Zero, preview.Size)),
                    trimRect.MidX);
            }

            if (ObjectPage is { } windowPage)
                return ObjectPopup(windowPage);

            if (Page is not { } roofPage)
                return null;

            int roofCount = Math.Min(roofPage.Items.Count, capacity);
            for (int i = 0; i < roofCount; i++)
            {
                var roofThumbRect = RoofThumbnail(i, canvas);
                if (!Contains(roofThumbRect, point))
                    continue;

                string title = _strings.RoofString(16, "Roof Patterns");
                string desc = _strings.RoofString(17, string.Empty);
                var previewImage = (i < _previews.Count ? _previews[i] : null) ?? _roofPatternFallbackPreview;
                return (
                    new OriginalCatalogPopup.Item(title, 0, desc, []),
                    new OriginalGameplayOverlay.Part(previewImage, new CGRect(CGPoint.Zero, previewImage.Size)),
                    roofThumbRect.MidX);
            }
            return null;
        }

        if (Page is not { } currentPage)
            return null;

        int pageCount = Math.Min(currentPage.Items.Count, capacity);
        for (int i = 0; i < pageCount; i++)
        {
            var thumbRect = ItemThumbnail(i, canvas);
            if (!Contains(thumbRect, point))
                continue;

            var item = currentPage.Items[i];
            if (Kind == BuildCatalogPage.CatalogKind.Water && item.Guid is null)
            {
                var preview = item.Id == 65535 ? _poolPopupPreview : _waterPopupPreview;
                return (
                    new OriginalCatalogPopup.Item(item.Name, item.Price, item.Description, []),
                    new OriginalGameplayOverlay.Part(preview, new CGRect(CGPoint.Zero, preview.Size)),
                    thumbRect.MidX);
            }

            var previewImg = i < _previews.Count ? _previews[i] : null;
            var iconImg = i < _icons.Count ? _icons[i] : null;
            return (
                new OriginalCatalogPopup.Item(
                    item.Name,
                    item.Price,
                    item.Description,
                    [],
                    Kind == BuildCatalogPage.CatalogKind.Floor && item.Guid is null),
                Icon(previewImg ?? iconImg, previewImg is null ? item.Icon : item.Preview, _unknown),
                thumbRect.MidX);
        }

        return null;
    }

    public List<OriginalGameplayOverlay.Part> Parts(
        CGSize canvas,
        int? budget = null,
        uint? selectedObject = null,
        bool? canUndo = null,
        bool? canRedo = null)
    {
        double top = canvas.Height - 183;
        var result = new List<OriginalGameplayOverlay.Part>
        {
            new(ActiveUniversal, new CGRect(0, top, _universal.Size.Width, _universal.Size.Height)),
            new(ActivePatch, new CGRect(113, top + 51, _patch.Size.Width, _patch.Size.Height))
        };

        int selectedTool = TerrainMode is not null
            ? 0
            : ObjectTool is { } tool
                ? tool.ButtonIndex()
                : Kind switch
                {
                    BuildCatalogPage.CatalogKind.Floor => 7,
                    BuildCatalogPage.CatalogKind.Wall => 3,
                    BuildCatalogPage.CatalogKind.Water => 1,
                    BuildCatalogPage.CatalogKind.Roof => 10,
                    BuildCatalogPage.CatalogKind.Foundation => -1,
                    _ => 2
                };

        for (int index = 0; index < _buttons.Length; index++)
        {
            var rect = ToolRect(index, canvas);
            bool hovered = HoveredPoint is { } hp && Contains(rect, hp);
            float uvX = !EnabledTools.Contains(index) ? 0.75f : index == selectedTool ? 0.25f : hovered ? 0.50f : 0f;
            result.Add(new OriginalGameplayOverlay.Part(_buttons[index], rect, new Vector4(uvX, 0f, 0.25f, 1f)));
        }

        {
            var rect = FoundationToolRect(canvas);
            bool hovered = HoveredPoint is { } hp && Contains(rect, hp);
            float uvX = !EnabledTools.Contains(2) ? 0.75f : ShowsFoundationPanel ? 0.25f : hovered ? 0.50f : 0f;
            result.Add(new OriginalGameplayOverlay.Part(_foundationTool, rect, new Vector4(uvX, 0f, 0.25f, 1f)));
        }

        if (ShowsFoundationPanel)
        {
            for (int index = 0; index < _foundationHeightButtons.Length; index++)
            {
                var rect = FoundationHeightButton(index, canvas);
                bool chosen = !FoundationHeightless && FoundationHeightIndex == index;
                bool hovered = !FoundationHeightless && HoveredPoint is { } hp && Contains(rect, hp);
                var art = FoundationHeightless ? RoofShapeIconArt.ButtonState.Disabled
                    : chosen ? RoofShapeIconArt.ButtonState.Selected
                    : RoofShapeIconArt.ButtonState.Normal;
                result.Add(new OriginalGameplayOverlay.Part(ActiveFrame, rect, new Vector4((chosen ? 1f : hovered ? 2f : 0f) / 4f, 0f, 0.25f, 1f)));
                result.Add(new OriginalGameplayOverlay.Part(_foundationHeightButtons[index][(int)art], new CGRect(rect.MinX + 4, rect.MinY + 4, 36, 36)));
            }
            for (int index = 0; index < _foundationIcons.Length; index++)
            {
                var rect = FoundationModeTile(index, canvas);
                bool hovered = HoveredPoint is { } hp && Contains(rect, hp);
                float state = FoundationModeIndex == index ? 1f : hovered ? 2f : 0f;
                result.Add(new OriginalGameplayOverlay.Part(ActiveFrame, rect, new Vector4(state / 4f, 0f, 0.25f, 1f)));
                result.Add(new OriginalGameplayOverlay.Part(_foundationIcons[index], new CGRect(rect.MinX + 4, rect.MinY + 4, 36, 36)));
            }
        }

        for (int index = 0; index < _historyIcons.Length; index++)
        {
            bool enabled = index == 0 ? canUndo == true : canRedo == true;
            var rect = OriginalBuildLayout.HistoryControl(index, canvas, _historyIcons[index].Size);
            bool hovered = HoveredPoint is { } hp && Contains(rect, hp);
            float uvX = !enabled ? 0.75f : hovered ? 0.50f : 0f;
            result.Add(new OriginalGameplayOverlay.Part(_historyIcons[index], rect, new Vector4(uvX, 0f, 0.25f, 1f)));
        }

        {
            var rect = EyedropperRect(canvas);
            bool hovered = HoveredPoint is { } hp && Contains(rect, hp);
            result.Add(new OriginalGameplayOverlay.Part(EditorToolIcons.PanelEyedropper(_device, EyedropperActive || hovered), rect));
        }

        if (ShowsRoofPanel)
        {
            for (int index = 0; index < 4; index++)
            {
                var rect = RoofPitchControl(index, canvas);
                bool selected = IsRoofPitchSelected(index);
                bool hovered = HoveredPoint is { } hp && Contains(rect, hp);
                float uvX = selected ? 0.25f : hovered ? 0.50f : 0f;
                result.Add(new OriginalGameplayOverlay.Part(_roofPitchButtons[index], rect, new Vector4(uvX, 0f, 0.25f, 1f)));
            }

            for (int index = 0; index < _roofShapeIcons.Length; index++)
            {
                var rect = RoofShapeTile(index, canvas);
                bool hovered = HoveredPoint is { } hp && Contains(rect, hp);
                float uvX = IsRoofShapeChosen(index) ? 0.25f : hovered ? 0.50f : 0f;
                result.Add(new OriginalGameplayOverlay.Part(_roofPatternTemplate, rect, new Vector4(uvX, 0f, 0.25f, 1f)));
                result.Add(new OriginalGameplayOverlay.Part(_roofShapeIcons[index], new CGRect(rect.MinX + 4, rect.MinY + 4, 36, 36)));
            }

            {
                var rect = RoofTrimTile(canvas);
                bool hovered = HoveredPoint is { } th && Contains(rect, th);
                result.Add(new OriginalGameplayOverlay.Part(_roofPatternTemplate, rect, new Vector4(hovered ? 0.50f : 0f, 0f, 0.25f, 1f)));
                result.Add(new OriginalGameplayOverlay.Part(_roofTrimIcons[SelectedRoofTrimChoice], new CGRect(rect.MinX + 4, rect.MinY + 4, 36, 36)));
            }
        }

        int capacity = VisibleCapacity(canvas);
        if (ObjectPage is { } objPage)
        {
            OriginalGameplayOverlay.Part? hoveredPricePart = null;
            int count = Math.Min(objPage.Items.Count, capacity);
            for (int index = 0; index < count; index++)
            {
                var item = objPage.Items[index];
                var rect = ItemThumbnail(index, canvas);
                bool chosen = (ShowsRoofPanel ? _dormerWindow : selectedObject ?? SelectedObjectGUID) is { } targetGuid && item.Guid == targetGuid;
                bool hovered = HoveredPoint is { } hp && Contains(rect, hp);
                if (ShowsRoofPanel)
                {
                    float uvX = chosen ? 0.25f : hovered ? 0.50f : 0f;
                    result.Add(new OriginalGameplayOverlay.Part(_roofPatternTemplate, rect, new Vector4(uvX, 0f, 0.25f, 1f)));
                    result.Add(Fit(IconAt(index, item.Icon, highlighted: chosen || hovered), new CGRect(rect.MinX + 4, rect.MinY + 4, 36, 36)));
                }
                else
                {
                    float state = chosen ? 1f : hovered ? 2f : 0f;
                    result.Add(new OriginalGameplayOverlay.Part(ActiveFrame, rect, new Vector4(state / 4f, 0f, 0.25f, 1f)));
                }
                OriginalGameplayOverlay.Part objThumbPart = SimsBitmapFont.SharpTextEnabled
                    && index < _previews.Count
                    && _previews[index] is { } hdObjPreview
                    && item.Preview is not null
                    ? Icon(hdObjPreview, item.Preview, _unknown)
                    : IconAt(index, item.Icon, highlighted: chosen || hovered);
                if (!ShowsRoofPanel)
                    result.Add(Fit(objThumbPart, rect));
                if (hovered && ObjectTool != OriginalBuildObjectTool.Hand
                    && PriceTooltip(item.Price, budget is { } b && item.Price > b) is { } tip)
                {
                    hoveredPricePart = new OriginalGameplayOverlay.Part(
                        tip,
                        new CGRect(rect.MinX, rect.MaxY - tip.Size.Height, tip.Size.Width, tip.Size.Height));
                }
            }

            if (hoveredPricePart is { } pricePart)
                result.Add(pricePart);

            foreach (bool forward in new[] { false, true })
            {
                bool enabled = forward ? objPage.NextOffset(capacity) is not null : objPage.Offset > 0;
                var rect = ArrowRect(forward, canvas);
                bool hovered = HoveredPoint is { } hp && Contains(rect, hp);
                float uvX = !enabled ? 0.75f : hovered ? 0.50f : 0f;
                result.Add(new OriginalGameplayOverlay.Part(forward ? _next : _previous, rect, new Vector4(uvX, 0f, 0.25f, 1f)));
            }
        }

        if (TerrainMode is not null)
        {
            OriginalGameplayOverlay.Part? hoveredPricePart = null;
            for (int index = 0; index < TerrainModes.Length; index++)
            {
                var mode = TerrainModes[index].Mode;
                var slot = OriginalBuildLayout.Thumbnail(index, canvas);
                var icon = _terrainModeIcons[index];
                var frameSize = new CGSize(icon.Size.Width / 4.0, icon.Size.Height);
                var rect = new CGRect(
                    slot.MinX + Math.Floor((slot.Width - frameSize.Width) / 2.0),
                    slot.MinY + Math.Floor((slot.Height - frameSize.Height) / 2.0),
                    frameSize.Width,
                    frameSize.Height);
                bool chosen = mode == TerrainMode;
                bool hovered = HoveredPoint is { } hp && Contains(slot, hp);
                float uvX = chosen ? 0.25f : hovered ? 0.50f : 0f;
                result.Add(new OriginalGameplayOverlay.Part(icon, rect, new Vector4(uvX, 0f, 0.25f, 1f)));
                if (hovered)
                {
                    var info = _strings.TerrainCatalogItem(mode);
                    if (PriceTooltip(info.Price, budget is { } b && info.Price > b) is { } tip)
                    {
                        hoveredPricePart = new OriginalGameplayOverlay.Part(
                            tip,
                            new CGRect(slot.MinX, slot.MaxY - tip.Size.Height, tip.Size.Width, tip.Size.Height));
                    }
                }
            }

            if (hoveredPricePart is { } pricePart)
                result.Add(pricePart);
        }

        if (Page is { } currentPage)
        {
            OriginalGameplayOverlay.Part? hoveredPricePart = null;
            int count = Math.Min(currentPage.Items.Count, capacity);
            for (int index = 0; index < count; index++)
            {
                var item = currentPage.Items[index];
                var rect = ItemThumbnail(index, canvas);
                bool chosen = item.Guid is { } guid
                    ? (SelectedObjectGUID ?? selectedObject) is { } targetGuid && guid == targetGuid
                    : Selected is { } selId && item.Id == selId;
                bool hovered = HoveredPoint is { } hp && Contains(rect, hp);

                if (ShowsRoofPanel)
                {
                    float uvX = chosen ? 0.25f : hovered ? 0.50f : 0f;
                    result.Add(new OriginalGameplayOverlay.Part(_roofPatternTemplate, rect, new Vector4(uvX, 0f, 0.25f, 1f)));
                    if (index < _icons.Count && _icons[index] is { } roofImage && roofImage.Size.Width > 0 && roofImage.Size.Height > 0)
                    {
                        double w = Math.Min(36.0, roofImage.Size.Width);
                        double h = Math.Min(36.0, roofImage.Size.Height);
                        double ox = 4.0 + Math.Floor((36.0 - w) / 2.0);
                        double oy = 4.0 + Math.Floor((36.0 - h) / 2.0);
                        result.Add(new OriginalGameplayOverlay.Part(
                            roofImage,
                            new CGRect(rect.MinX + ox, rect.MinY + oy, w, h),
                            new Vector4(0f, 0f, (float)(w / roofImage.Size.Width), (float)(h / roofImage.Size.Height))));
                    }
                }
                else if (Kind == BuildCatalogPage.CatalogKind.Water && item.Guid is null)
                {
                    var toolSheet = item.Id == 65535 ? _poolToolIcon : _waterToolIcon;
                    float uvX = chosen ? 0.25f : hovered ? 0.50f : 0f;
                    result.Add(new OriginalGameplayOverlay.Part(toolSheet, rect, new Vector4(uvX, 0f, 0.25f, 1f)));
                }
                else
                {
                    float state = chosen ? 1f : hovered ? 2f : 0f;
                    result.Add(new OriginalGameplayOverlay.Part(ActiveFrame, rect, new Vector4(state / 4f, 0f, 0.25f, 1f)));
                    OriginalGameplayOverlay.Part buildThumbPart = SimsBitmapFont.SharpTextEnabled
                        && item.Guid is not null
                        && index < _previews.Count
                        && _previews[index] is { } hdBuildPreview
                        && item.Preview is not null
                        ? Icon(hdBuildPreview, item.Preview, _unknown)
                        : IconAt(index, item.Icon, highlighted: chosen || hovered);
                    result.Add(Fit(buildThumbPart, rect));
                }

                if (hovered && !ShowsRoofPanel && PriceTooltip(item.Price, budget is { } b && item.Price > b) is { } tip)
                {
                    hoveredPricePart = new OriginalGameplayOverlay.Part(
                        tip,
                        new CGRect(rect.MinX, rect.MaxY - tip.Size.Height, tip.Size.Width, tip.Size.Height));
                }
            }

            if (hoveredPricePart is { } pricePart)
                result.Add(pricePart);

            foreach (bool forward in new[] { false, true })
            {
                bool enabled = forward ? currentPage.NextOffset(capacity) is not null : currentPage.Offset > 0;
                var rect = ArrowRect(forward, canvas);
                bool hovered = HoveredPoint is { } hp && Contains(rect, hp);
                float uvX = !enabled ? 0.75f : hovered ? 0.50f : 0f;
                result.Add(new OriginalGameplayOverlay.Part(forward ? _next : _previous, rect, new Vector4(uvX, 0f, 0.25f, 1f)));
            }
        }

        return result;
    }

    private static bool Contains(CGRect rect, CGPoint point) =>
        rect.Width > 0 && rect.Height > 0 &&
        point.X >= rect.X && point.X < rect.X + rect.Width &&
        point.Y >= rect.Y && point.Y < rect.Y + rect.Height;
}
