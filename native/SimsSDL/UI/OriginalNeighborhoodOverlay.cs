using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SimsNative.Plugins;
using SimsSDL;
using SimsSDL.Client;

namespace SimsSDL.UI;

public enum BannerAction
{
    SelectFamily,
    Bulldoze,
    Quit,
    Internet,
    Credits,
    ImportFamily,
    Downtown,
    SimsLogo,
    Vacation,
    Rezone,
    StudioTown,
    MagicTown,
    ReturnHome,
    Mods,
    Neighborhoods
}

public static class BannerActionExtensions
{
    private static readonly BannerAction[] AllBannerActions = Enum.GetValues<BannerAction>();

    public static IReadOnlyList<BannerAction> AllCases => AllBannerActions;

    public static IReadOnlyList<BannerAction> ActionsForMapMode(int mode)
    {
        if (mode == 1)
            return AllBannerActions.Where(static a => a != BannerAction.ReturnHome).ToArray();

        var list = new List<BannerAction>
        {
            BannerAction.ReturnHome,
            BannerAction.Mods,
            BannerAction.Internet,
            BannerAction.SimsLogo,
            BannerAction.ImportFamily,
            BannerAction.Bulldoze
        };
        if (mode == 7)
            list.Add(BannerAction.SelectFamily);
        return list;
    }

    public static string? VectorSvgStem(this BannerAction action) => action switch
    {
        BannerAction.SelectFamily => "movein",
        BannerAction.Bulldoze => "bulldoze",
        BannerAction.Quit => "exit",
        BannerAction.Internet => "inetbtn",
        BannerAction.Mods => "mods",
        BannerAction.Neighborhoods => "neighborhoods",
        BannerAction.ImportFamily => "import",
        BannerAction.Downtown => "downtown",
        BannerAction.SimsLogo => "thesimslogo",
        BannerAction.Vacation => "vacation",
        BannerAction.Rezone => "rezone",
        BannerAction.StudioTown => "studiotown",
        BannerAction.MagicTown => "magicland",
        BannerAction.ReturnHome => "return",
        _ => null
    };

    public static VectorBannerRenderer.ButtonKind VectorButtonKind(this BannerAction action) => action switch
    {
        BannerAction.Internet => VectorBannerRenderer.ButtonKind.InsetRing39,
        _ => VectorBannerRenderer.ButtonKind.Medallion53
    };

    public static float RingCenterX1x(this BannerAction action) => action switch
    {
        BannerAction.Internet => 19.97f,
        BannerAction.SelectFamily => 24.32f,
        BannerAction.ImportFamily => 24.56f,
        BannerAction.Downtown => 24.87f,
        BannerAction.ReturnHome => 27.14f,
        BannerAction.Quit => 25.59f,
        _ => 25.22f
    };

    public static bool HasLowerCollarBulge(this BannerAction action) =>
        action is BannerAction.SelectFamily
            or BannerAction.ImportFamily
            or BannerAction.Bulldoze
            or BannerAction.Rezone
            or BannerAction.Downtown
            or BannerAction.Vacation
            or BannerAction.StudioTown
            or BannerAction.MagicTown
            or BannerAction.Quit
            or BannerAction.ReturnHome
            or BannerAction.Neighborhoods
            or BannerAction.Mods;

    public static string Resource(this BannerAction action, int mapMode) => action switch
    {
        BannerAction.SelectFamily => "UIGraphics/NghUI/MoveIn.bmp",
        BannerAction.Bulldoze => mapMode == 1 ? "UIGraphics/NghUI/Bulldoze.bmp" : "UIGraphics/Downtown/Bulldoze.bmp",
        BannerAction.Quit => "UIGraphics/NghUI/Exit.bmp",
        BannerAction.Internet => "UIGraphics/NghUI/InetBtn.bmp",
        BannerAction.Mods or BannerAction.Neighborhoods => "UIGraphics/NghUI/MoveIn.bmp",
        BannerAction.Credits => "UIGraphics/Nbhd/CreditBtn.BMP",
        BannerAction.ImportFamily => mapMode switch
        {
            2 => "UIGraphics/Downtown/Import.bmp",
            3 => "UIGraphics/VIsland/Import.bmp",
            5 => "UIGraphics/Studiotown/Import.bmp",
            7 => "UIGraphics/Magicland/Import.bmp",
            _ => "UIGraphics/NghUI/Import.bmp"
        },
        BannerAction.Downtown => "UIGraphics/NghUI/Downtown.bmp",
        BannerAction.SimsLogo => "UIGraphics/Downtown/TheSimsLogo.bmp",
        BannerAction.Vacation => "UIGraphics/NghUI/Vacation.bmp",
        BannerAction.Rezone => "UIGraphics/NghUI/Rezone.bmp",
        BannerAction.StudioTown => "UIGraphics/NghUI/Studiotown.bmp",
        BannerAction.MagicTown => "UIGraphics/NghUI/Magicland.bmp",
        BannerAction.ReturnHome => "UIGraphics/Downtown/Return.bmp",
        _ => "UIGraphics/NghUI/MoveIn.bmp"
    };

    public static CGPoint Position(this BannerAction action, int mapMode) => action switch
    {
        BannerAction.SelectFamily => new CGPoint(200, 0),
        BannerAction.Bulldoze => new CGPoint(mapMode == 1 ? 300 : 373, 0),
        BannerAction.Quit => new CGPoint(600, 0),
        BannerAction.Neighborhoods => new CGPoint(150, 0),
        BannerAction.Mods => new CGPoint(mapMode == 1 ? 650 : 472, 0),
        BannerAction.Internet => new CGPoint(758, 0),
        BannerAction.Credits => new CGPoint(195, 540),
        BannerAction.ImportFamily => new CGPoint(mapMode == 1 ? 250 : 422, 0),
        BannerAction.Downtown => new CGPoint(400, 0),
        BannerAction.SimsLogo => new CGPoint(5, 0),
        BannerAction.Vacation => new CGPoint(450, 0),
        BannerAction.Rezone => new CGPoint(350, 0),
        BannerAction.StudioTown => new CGPoint(500, 0),
        BannerAction.MagicTown => new CGPoint(550, 0),
        BannerAction.ReturnHome => new CGPoint(323, 0),
        _ => CGPoint.Zero
    };

    public static int FrameCount(this BannerAction action) => action == BannerAction.SimsLogo ? 1 : 4;

    public static int TooltipIndex(this BannerAction action) => action switch
    {
        BannerAction.SelectFamily => 0,
        BannerAction.Bulldoze => 1,
        BannerAction.Quit => 2,
        BannerAction.Internet => 3,
        BannerAction.ImportFamily => 6,
        BannerAction.Downtown => 7,
        BannerAction.Credits or BannerAction.SimsLogo => 8,
        BannerAction.Vacation => 9,
        BannerAction.Rezone => 10,
        BannerAction.StudioTown => 11,
        BannerAction.MagicTown => 12,
        BannerAction.ReturnHome => 0,
        _ => 0
    };

    private static readonly string[] FallbackTooltips =
    [
        "Select or Create Family",
        "Evict or Bulldoze",
        "Quit",
        "View Web Pages",
        "Switch To Previous Neighborhood",
        "Switch To Next Neighborhood",
        "Import Family",
        "Switch to Downtown View",
        "Credits",
        "Switch to Vacation Island View",
        "Evict or Rezone",
        "Switch to Studio Town View",
        "Switch to Magic Town View"
    ];

    public static string FallbackTooltip(this BannerAction action) => action switch
    {
        BannerAction.ReturnHome => "Return to Neighborhood View",
        BannerAction.Mods => "Mods & Custom Content",
        BannerAction.Neighborhoods => "Choose Neighborhood",
        _ => FallbackTooltips[action.TooltipIndex()]
    };

    public static int? MapMode(this BannerAction action) => action switch
    {
        BannerAction.Downtown => 2,
        BannerAction.Vacation => 3,
        BannerAction.StudioTown => 5,
        BannerAction.MagicTown => 7,
        _ => null
    };

    public static string? RequiredPackFolder(this BannerAction action) => action switch
    {
        BannerAction.Downtown => "ExpansionPack3",
        BannerAction.Vacation => "ExpansionPack4",
        BannerAction.StudioTown => "ExpansionPack6",
        BannerAction.MagicTown => "ExpansionPack7",
        _ => null
    };

    public static int? MissingPackTooltipIndex(this BannerAction action) => action switch
    {
        BannerAction.Downtown => 0,
        BannerAction.Vacation => 1,
        BannerAction.StudioTown => 3,
        BannerAction.MagicTown => 4,
        _ => null
    };

    public static bool IsTravelButton(this BannerAction action) => action.MapMode() is not null;
}

public sealed class OriginalNeighborhoodOverlay
{
    public sealed record Manifest
    {
        public sealed record AnimationLayer
        {
            [JsonPropertyName("positionX")]
            public float PositionX { get; init; }

            [JsonPropertyName("positionY")]
            public float PositionY { get; init; }

            [JsonPropertyName("frameResources")]
            public IReadOnlyList<string> FrameResources { get; init; } = [];
        }

        public sealed record Entry
        {
            public sealed record ScrapbookPhotoSource
            {
                [JsonPropertyName("image")]
                public string Image { get; init; } = string.Empty;

                [JsonPropertyName("thumbnail")]
                public string? Thumbnail { get; init; }

                [JsonPropertyName("caption")]
                public string Caption { get; init; } = string.Empty;
            }

            public sealed record HouseRenderScenes
            {
                [JsonPropertyName("thumbnail")]
                public string Thumbnail { get; init; } = string.Empty;

                [JsonPropertyName("exterior")]
                public string Exterior { get; init; } = string.Empty;

                [JsonPropertyName("floor1")]
                public string Floor1 { get; init; } = string.Empty;

                [JsonPropertyName("floor2")]
                public string? Floor2 { get; init; }
            }

            [JsonPropertyName("house")]
            public int House { get; init; }

            [JsonPropertyName("x")]
            public float X { get; init; }

            [JsonPropertyName("y")]
            public float Y { get; init; }

            [JsonPropertyName("closedImagePath")]
            public string ClosedImagePath { get; init; } = string.Empty;

            [JsonPropertyName("openImagePath")]
            public string OpenImagePath { get; init; } = string.Empty;

            [JsonPropertyName("closedImageWidth")]
            public int ClosedImageWidth { get; init; }

            [JsonPropertyName("closedImageHeight")]
            public int ClosedImageHeight { get; init; }

            [JsonPropertyName("openImageWidth")]
            public int OpenImageWidth { get; init; }

            [JsonPropertyName("openImageHeight")]
            public int OpenImageHeight { get; init; }

            [JsonPropertyName("thumbWidth")]
            public int ThumbWidth { get; init; }

            [JsonPropertyName("thumbHeight")]
            public int ThumbHeight { get; init; }

            [JsonPropertyName("xOff")]
            public int XOff { get; init; }

            [JsonPropertyName("baseYOff")]
            public int BaseYOff { get; init; }

            [JsonPropertyName("addYOff")]
            public int AddYOff { get; init; }

            [JsonPropertyName("occupied")]
            public bool Occupied { get; init; }

            [JsonPropertyName("residential")]
            public bool Residential { get; init; }

            [JsonPropertyName("availableForCreation")]
            public bool AvailableForCreation { get; init; }

            [JsonPropertyName("price")]
            public int? Price { get; init; }

            [JsonPropertyName("community")]
            public bool? Community { get; init; }

            [JsonPropertyName("filterFlags")]
            public int? FilterFlags { get; init; }

            [JsonPropertyName("houseName")]
            public string? HouseName { get; init; }

            [JsonPropertyName("houseDescription")]
            public string? HouseDescription { get; init; }

            [JsonPropertyName("street")]
            public int? Street { get; init; }

            [JsonPropertyName("streetTemplate")]
            public string? StreetTemplate { get; init; }

            [JsonPropertyName("familyName")]
            public string? FamilyName { get; init; }

            [JsonPropertyName("familyNetWorth")]
            public int? FamilyNetWorth { get; init; }

            [JsonPropertyName("familyCashBalance")]
            public int? FamilyCashBalance { get; init; }

            [JsonPropertyName("familyFriends")]
            public int? FamilyFriends { get; init; }

            [JsonPropertyName("scrapbookPhotos")]
            public IReadOnlyList<ScrapbookPhotoSource>? ScrapbookPhotos { get; init; }

            [JsonPropertyName("bulldozed")]
            public bool? Bulldozed { get; init; }

            [JsonPropertyName("tutorialHouse")]
            public bool? TutorialHouse { get; init; }

            [JsonPropertyName("footprint")]
            public int[]? Footprint { get; init; }

            [JsonPropertyName("lotHasHouse")]
            public bool? LotHasHouse { get; init; }

            [JsonPropertyName("popupName")]
            public string? PopupName { get; init; }

            [JsonPropertyName("popupDescription")]
            public string? PopupDescription { get; init; }

            [JsonPropertyName("memberImages")]
            public IReadOnlyList<string?>? MemberImages { get; init; }

            [JsonPropertyName("memberNames")]
            public IReadOnlyList<string>? MemberNames { get; init; }

            [JsonPropertyName("memberProfiles")]
            public IReadOnlyList<NeighborhoodWebExport.MemberProfile?>? MemberProfiles { get; init; }

            [JsonPropertyName("houseSquareFeet")]
            public int? HouseSquareFeet { get; init; }

            [JsonPropertyName("houseBathrooms")]
            public int? HouseBathrooms { get; init; }

            [JsonPropertyName("houseBedrooms")]
            public int? HouseBedrooms { get; init; }

            [JsonPropertyName("houseFloors")]
            public int? HouseFloors { get; init; }

            [JsonPropertyName("houseValue")]
            public int? HouseValue { get; init; }

            [JsonPropertyName("houseSizeRating")]
            public int? HouseSizeRating { get; init; }

            [JsonPropertyName("houseFurnishingsRating")]
            public int? HouseFurnishingsRating { get; init; }

            [JsonPropertyName("houseYardRating")]
            public int? HouseYardRating { get; init; }

            [JsonPropertyName("houseUpkeepRating")]
            public int? HouseUpkeepRating { get; init; }

            [JsonPropertyName("houseLayoutRating")]
            public int? HouseLayoutRating { get; init; }

            [JsonPropertyName("renderScenes")]
            public HouseRenderScenes? RenderScenes { get; init; }

            [JsonPropertyName("onVacation")]
            public bool? OnVacation { get; init; }
        }

        public sealed record Import
        {
            [JsonPropertyName("file")]
            public string File { get; init; } = string.Empty;

            [JsonPropertyName("familyName")]
            public string FamilyName { get; init; } = string.Empty;

            [JsonPropertyName("house")]
            public int House { get; init; }

            [JsonPropertyName("members")]
            public IReadOnlyList<string> Members { get; init; } = [];
        }

        [JsonPropertyName("schemaVersion")]
        public int SchemaVersion { get; init; }

        [JsonPropertyName("mode")]
        public int Mode { get; init; }

        [JsonPropertyName("backgroundResource")]
        public string BackgroundResource { get; init; } = string.Empty;

        [JsonPropertyName("canvasWidth")]
        public int CanvasWidth { get; init; }

        [JsonPropertyName("canvasHeight")]
        public int CanvasHeight { get; init; }

        [JsonPropertyName("scale")]
        public float Scale { get; init; }

        [JsonPropertyName("pulsate")]
        public bool Pulsate { get; init; }

        [JsonPropertyName("frameDuration")]
        public int FrameDuration { get; init; }

        [JsonPropertyName("music")]
        public string? Music { get; init; }

        [JsonPropertyName("ambientSound")]
        public string? AmbientSound { get; init; }

        [JsonPropertyName("animationLayers")]
        public IReadOnlyList<AnimationLayer> AnimationLayers { get; init; } = [];

        [JsonPropertyName("entries")]
        public IReadOnlyList<Entry> Entries { get; init; } = [];

        [JsonPropertyName("families")]
        public IReadOnlyList<OriginalFamilyPickerOverlay.Family>? Families { get; init; }

        [JsonPropertyName("imports")]
        public IReadOnlyList<Import>? Imports { get; init; }

        [JsonPropertyName("importEnabled")]
        public bool? ImportEnabled { get; init; }

        [JsonPropertyName("travelFilter")]
        public int? TravelFilter { get; init; }

        [JsonPropertyName("backgroundImagePath")]
        public string? BackgroundImagePath { get; init; }

        [JsonPropertyName("neighborhood")]
        public int? Neighborhood { get; init; }

        [JsonPropertyName("neighborhoods")]
        public IReadOnlyList<int>? Neighborhoods { get; init; }

        [JsonPropertyName("neighborhoodNames")]
        public Dictionary<string, string>? NeighborhoodNames { get; init; }
    }

    public readonly record struct DrawItem
    {
        public OriginalGameplayOverlay.Image Image { get; init; }
        public CGRect Rect { get; init; }
        public float Opacity { get; init; }
        public Vector4 UV { get; init; }

        public DrawItem(
            OriginalGameplayOverlay.Image image,
            CGRect rect,
            float opacity = 1f,
            Vector4? uv = null)
        {
            Image = image;
            Rect = rect;
            Opacity = opacity;
            UV = uv ?? new Vector4(0f, 0f, 1f, 1f);
        }
    }

    private sealed class House(
        Manifest.Entry entry,
        OriginalGameplayOverlay.Image closed,
        OriginalGameplayOverlay.Image open,
        CGRect hitRect,
        IReadOnlyList<OriginalGameplayOverlay.Image?> memberPortraits)
    {
        public Manifest.Entry Entry { get; set; } = entry;
        public OriginalGameplayOverlay.Image Closed { get; set; } = closed;
        public OriginalGameplayOverlay.Image Open { get; set; } = open;
        public double XOff { get; set; } = entry.XOff;
        public double BaseYOff { get; set; } = entry.BaseYOff;
        public double AddYOff { get; set; } = entry.AddYOff;
        public bool HasHighResThumbnail { get; set; }
        public CGRect HitRect { get; set; } = hitRect;
        public OriginalGameplayOverlay.Image? Zone { get; set; }
        public OriginalGameplayOverlay.Image? Highlight { get; init; }
        public IReadOnlyList<OriginalGameplayOverlay.Image?> MemberPortraits { get; } = memberPortraits;
    }

    private sealed record RolloverCard(
        int House,
        CGSize BoxSize,
        IReadOnlyList<OriginalGameplayOverlay.Image?> Lines,
        int LineHeight,
        IReadOnlyList<(NeighborhoodRolloverLayout.Rect Rect, OriginalGameplayOverlay.Image Image)> Portraits);

    private sealed record Animation(
        CGPoint Position,
        IReadOnlyList<OriginalGameplayOverlay.Image> Frames);

    public const int NewFamilyFunds = 20_000;

    private static readonly IReadOnlyDictionary<int, string> RolloverFallbacks = new Dictionary<int, string>
    {
        [0] = "The %s Family\r\nNet Worth: %s\r\nFriends: %d",
        [1] = "%s\r\n%s\r\nCost: %s\r\nPick or create a family and move them in to play.",
        [2] = "%s\r\n%s\r\nCost: %s\r\nThe %s family only has %s.  They can't afford this house.",
        [3] = "%s\r\n%s\r\nCost: %s\r\nThis could be the house of your dreams!  If you buy, the family will have %s to spend on household items.",
        [4] = "%s\r\n%s\r\nCost: %s\r\nThe %s family only has %s.  They can't afford this lot.",
        [5] = "%s\r\n%s\r\nCost: %s\r\nThis could be the lot of your dreams!  If you buy this lot, the family will have %s to spend to build a house and buy household items.",
        [6] = "To learn how to play the game...",
        [8] = "Can't move in to the tutorial house!",
        [9] = "The %s Family\r\nNet Worth: %s\r\nFriends: %d\r\nClick to evict this family.",
        [10] = "Click to demolish this house.",
        [11] = "There is no one to evict and nothing to demolish.",
        [17] = "%s\r\n%s\r\nThis is a community lot.",
        [18] = "%s\r\n%s\r\nYou cannot move in here. It is not a residential lot. ",
        [12] = "You cannot bulldoze the tutorial house until after you do the tutorial.",
        [19] = "%s\r\n%s\r\nClick to rezone this lot.",
        [20] = "%s\r\n%s\r\nThis is a Residential lot. You cannot visit here.",
        [21] = "%s\r\n%s\r\nThis is a Community lot. Please click here to visit.",
        [22] = "No Name",
        [23] = "No Description",
        [28] = "%s\r\n%s\r\nThis is a private Creepy Hollow lot. You cannot visit here.",
        [29] = "%s\r\n%s\r\nCost: %s   MagiCoins: %s\r\nPick or create a family and move them in to play.",
        [31] = "%s\r\n%s\r\nCost: %s   MagiCoins: %s\r\nThis could be the house of your dreams, or other people's nightmares! You have enough Simoleons and MagiCoins to move in.",
        [34] = "The %s Family\r\nNet Worth: %s  MagiCoins: %s\r\nFriends: %d",
        [35] = "The %s Family\r\nNet Worth: %s  MagiCoins: %s\r\nFriends: %d\r\nClick to evict this family.",
        [36] = "%s\r\n%s\r\nCost: %s   MagiCoins: %s\r\nThe %s family has %s MagiCoins. They don't have enough MagiCoins to move in.",
        [37] = "%s\r\n%s\r\nCost: %s   MagiCoins: %s\r\nThe %s family has %s MagiCoins. They don't have enough MagiCoins or Simoleons to move in.",
        [38] = "%s\r\n%s\r\nCost: %s   MagiCoins: %s\r\nThe %s family only has %s. They can't afford this house."
    };

    private sealed class ModeTravelFilter
    {
        public IReadOnlyList<int> Masks { get; }
        public IReadOnlyList<int> Positions { get; }
        public int AvailableMask { get; }
        public int SelectedMask { get; private set; }

        // Mask of the house button that marks residential lots the household can visit (Old Town only), or 0.
        public int ResidentialMask { get; }

        public ModeTravelFilter(
            IReadOnlyList<int> masks,
            IReadOnlyList<int> positions,
            IReadOnlyList<int> communityFlags,
            int savedMask,
            int residentialMask = 0,
            bool hasVisitableHomes = false)
        {
            Masks = masks;
            Positions = positions;
            ResidentialMask = residentialMask;
            int available = 0;
            for (int i = 0; i < communityFlags.Count; i++)
                available |= communityFlags[i];
            if (residentialMask != 0 && hasVisitableHomes)
                available |= residentialMask;
            AvailableMask = available;
            if (masks.Contains(savedMask) && (available == 0 || (available & savedMask) != 0))
            {
                SelectedMask = savedMask;
            }
            else
            {
                int firstEnabled = masks[0];
                for (int i = 0; i < masks.Count; i++)
                {
                    if ((available & masks[i]) != 0)
                    {
                        firstEnabled = masks[i];
                        break;
                    }
                }
                SelectedMask = firstEnabled;
            }
        }

        public bool IsEnabled(int index) =>
            index >= 0 && index < Masks.Count && (AvailableMask & Masks[index]) != 0;

        public void Select(int index)
        {
            if (IsEnabled(index))
                SelectedMask = Masks[index];
        }

        public bool Marks(bool community, int flags, bool visitableHome = false) =>
            ResidentialMask != 0 && SelectedMask == ResidentialMask
                ? visitableHome
                : community && (flags & SelectedMask) != 0;
    }

    private sealed record FilterButtonSpec(int Mask, string ButtonName, string MarkerName);

    private sealed class NessieState
    {
        public bool Active;
        public double StartedAt;
        public double LastRollSecond = -1.0;
        public float StartX;
        public float StartY;
        public float StopX;
    }

    private sealed class CarAgent
    {
        public float X;
        public float Y;
        public float Dx;
        public float Dy;
        public int SpriteIndex;
    }

    public OriginalGameplayOverlay.Image Background { get; }
    private readonly OriginalGameplayOverlay.Image _outerFill;
    private readonly OriginalGameplayOverlay.Image? _largeBackground;
    private readonly ExtendedNeighborhoodBackdrop.Result? _extendedBackground;
    public int Mode { get; }
    public int Neighborhood { get; }
    private readonly Dictionary<int, string> _townNames;
    public IReadOnlyList<int> Neighborhoods { get; }
    private readonly UIDevice _device;
    private readonly string _sessionRoot;
    public string? Music { get; }
    public string? AmbientSound { get; }
    private readonly House[] _houses;
    private House[] _housesBackToFront;
    private readonly IReadOnlyList<Manifest.Entry> _entries;

    internal IReadOnlyList<Manifest.Entry> HouseEntries => _entries;

    internal void ApplyHighResHouseThumbnail(
        int house,
        OriginalGameplayOverlay.Image closed,
        OriginalGameplayOverlay.Image open,
        double xOff,
        double baseYOff,
        double addYOff)
    {
        for (int i = 0; i < _houses.Length; i++)
        {
            if (_houses[i].Entry.House == house)
            {
                _houses[i].Closed = closed;
                _houses[i].Open = open;
                _houses[i].XOff = xOff;
                _houses[i].BaseYOff = baseYOff;
                _houses[i].AddYOff = addYOff;
                _houses[i].HasHighResThumbnail = true;
                break;
            }
        }
    }

    internal (int ClosedPixelWidth, int ClosedPixelHeight, int OpenPixelWidth, int OpenPixelHeight)? HouseTexturePixelSize(int house)
    {
        for (int i = 0; i < _houses.Length; i++)
        {
            if (_houses[i].Entry.House == house)
            {
                var h = _houses[i];
                return (h.Closed.Texture.Width, h.Closed.Texture.Height, h.Open.Texture.Width, h.Open.Texture.Height);
            }
        }
        return null;
    }

    public IReadOnlyList<OriginalFamilyPickerOverlay.Family> Families { get; }

    public IReadOnlyList<Manifest.Import> Imports { get; }

    private readonly bool _importEnabled;
    private readonly int _savedTravelFilter;
    public int? HoveredHouse { get; private set; }
    private readonly OriginalGameplayOverlay.Image? _vacationMark;
    private readonly int _canvasWidth;
    private readonly int _canvasHeight;
    private readonly float _houseScale;
    private readonly bool _customMap;
    private readonly bool _projectMap;
    private readonly bool _pulsate;
    private readonly double _frameDuration;
    private readonly Animation[] _animations;
    private readonly double _startedAt = MonotonicNowSeconds();
    private readonly GameContent _content;
    private readonly OriginalUIStrings _strings;
    private readonly SimsBitmapFont? _font;
    private readonly SimsBitmapFont? _tooltipFont;
    private OriginalGameplayOverlay.Image? _neighborhoodNumberImage;
    private readonly OriginalGameplayOverlay.Image? _rolloverBackground;
    private readonly float _rolloverBackgroundOpacity;
    private OriginalGameplayOverlay.Image? _banner;
    private bool _builtVectorBanner;
    private ModeTravelFilter? _travelFilter;
    private int? _hoveredTravelFilter;
    private readonly OriginalGameplayOverlay.Image? _filterToolbar;
    private readonly List<OriginalGameplayOverlay.Image> _filterButtons = [];
    private readonly Dictionary<int, OriginalGameplayOverlay.Image> _filterMarkers = [];
    private readonly IReadOnlyList<int> _filterMasks = [];
    private readonly IReadOnlyList<int> _filterPositions = [];
    private readonly List<OriginalGameplayOverlay.Image> _nessieFrames = [];
    private readonly NessieState _nessie = new();
    private readonly List<OriginalGameplayOverlay.Image> _carFrames = [];
    private readonly List<CarAgent> _cars = [];
    private bool _carsActive;
    private int _carsSpeed = 1;
    private double _carsStartedAt;
    private readonly List<OriginalGameplayOverlay.Image> _balloonFrames = [];
    private Dictionary<BannerAction, OriginalGameplayOverlay.Image> _bannerButtons = [];
    private readonly Dictionary<BannerAction, string> _bannerTooltips;
    private readonly HashSet<BannerAction> _installedBannerActions;
    public BannerAction? HoveredBanner { get; private set; }
    private RolloverCard? _rolloverCache;

    private (BannerAction Action, string Text, OriginalGameplayOverlay.Image Image)? _bannerTip;
    private BannerAction? _hoveredTipAction;
    private double? _bannerTipStartedAt;
    private bool _bannerTipQuickTips = true;

    public bool EvictMode { get; private set; }
    public OriginalFamilyPickerOverlay.Family? MovingInFamily { get; private set; }
    public bool RezoneMode { get; private set; }
    public Action<string>? PlaySound { get; set; }

    public OriginalNeighborhoodOverlay(
        GameContent content,
        UIDevice device,
        string manifestPath,
        string sessionPath,
        SimsBitmapFont? font = null,
        ClientPluginHost? clientPlugins = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(manifestPath);
        ArgumentNullException.ThrowIfNull(sessionPath);

        _content = content;
        _strings = new OriginalUIStrings(content);
        _font = font;
        SimsBitmapFont? tipFont = font;
        foreach (string tipFontPath in new[] { "UIGraphics/Fonts/variablesans_09.ffn", "UIGraphics/Fonts/variablesans_08.ffn" })
        {
            try
            {
                tipFont = new SimsBitmapFont(content.Read(tipFontPath));
                break;
            }
            catch
            {
            }
        }
        _tooltipFont = tipFont;
        _device = device;

        if (font is null)
        {
            _rolloverBackground = null;
            _rolloverBackgroundOpacity = 0f;
        }
        else
        {
            float interiorGammaAlpha = ReadRolloverInteriorAlpha(content);
            float interiorLinearOpacity = GammaCoverageToLinear(interiorGammaAlpha);
            var tiler = new SimsTarga(content.Read("UIGraphics/Nbhd/HotSpotPopupTiler.tga"));
            byte[] tilerRgba = (byte[])tiler.Rgba.Clone();
            if (interiorLinearOpacity > 0f)
            {
                for (int i = 0; i < tilerRgba.Length; i += 4)
                {
                    byte rawAlpha = tilerRgba[i + 3];
                    if (rawAlpha is > 0 and < 255)
                    {
                        float linearCoverage = GammaCoverageToLinear((rawAlpha / 255f) * interiorGammaAlpha);
                        tilerRgba[i + 3] = (byte)Math.Clamp(MathF.Round(255f * linearCoverage / interiorLinearOpacity), 0f, 255f);
                    }
                }
            }
            _rolloverBackground = OriginalGameplayOverlay.CreateImage(device, tiler.Width, tiler.Height, tilerRgba);
            _rolloverBackgroundOpacity = interiorLinearOpacity;
        }

        var manifestInfo = new FileInfo(manifestPath);
        if (!manifestInfo.Exists)
            throw new FileNotFoundException("Neighborhood manifest not found", manifestPath);
        if (manifestInfo.Length > 4 * 1024 * 1024)
            throw new ContentError("Neighborhood manifest exceeds 4 MiB");

        byte[] manifestData = File.ReadAllBytes(manifestPath);
        if (manifestData.Length > 4 * 1024 * 1024)
            throw new ContentError("Neighborhood manifest exceeds 4 MiB");

        var manifest = JsonSerializer.Deserialize<Manifest>(manifestData)
            ?? throw new ContentError("Neighborhood manifest decoded to null");

        OriginalGameplayOverlay.Image ClassicBitmapImage(string path)
        {
            var bitmap = new SimsBitmap(content.Read(path));
            return OriginalGameplayOverlay.CreateImage(device, bitmap.Width, bitmap.Height, bitmap.Rgba, magenta: true);
        }

        OriginalGameplayOverlay.Image? TryBannerImage(string path)
        {
            try
            {
                return ClassicBitmapImage(path);
            }
            catch
            {
                return null;
            }
        }

        if (manifest.Mode is 2 or 3 or 4 or 5 or 7)
        {
            string toolbarPrimary = manifest.Mode switch
            {
                5 => "UIGraphics/NghUI/filter_toolbar_Studiotown.bmp",
                _ => "UIGraphics/NghUI/filter_toolbar_Unleashed.bmp"
            };
            _filterToolbar = TryBannerImage(toolbarPrimary) ?? TryBannerImage("UIGraphics/NghUI/filter_toolbar.bmp");

            FilterButtonSpec[] specs = manifest.Mode switch
            {
                5 =>
                [
                    new(0x20, "SmallAnimal", "FilterSmallAnimal"),
                    new(0x08, "Shopping", "FilterShopping"),
                    new(0x04, "Gardening", "FilterGardening"),
                    new(0x02, "Food", "FilterFood"),
                    new(0x40, "Recreation", "FilterPark"),
                    new(0x80, "Spa", "FilterSpa"),
                    new(0x100, "Movie", "FilterMovie"),
                    new(0x200, "Model", "FilterModel"),
                    new(0x400, "Music", "FilterMusic")
                ],
                7 =>
                [
                    new(0x1000, "Rides", "FilterRides"),
                    new(0x20, "SmallAnimal", "FilterSmallAnimal"),
                    new(0x08, "Shopping", "FilterShopping"),
                    new(0x04, "Gardening", "FilterGardening"),
                    new(0x02, "Food", "FilterFood"),
                    new(0x40, "Recreation", "FilterPark"),
                    new(0x800, "Magic", "FilterMagic")
                ],
                _ =>
                [
                    new(0x10, "DogCat", "FilterDogCat"),
                    new(0x20, "SmallAnimal", "FilterSmallAnimal"),
                    new(0x08, "Shopping", "FilterShopping"),
                    new(0x04, "Gardening", "FilterGardening"),
                    new(0x02, "Food", "FilterFood"),
                    new(0x40, "Recreation", "FilterPark"),
                    new(0x01, "Lodging", "FilterLodging")
                ]
            };

            _filterMasks = specs.Select(static s => s.Mask).ToArray();
            _filterPositions = manifest.Mode == 5
                ? [175, 225, 275, 325, 375, 425, 475, 525, 575]
                : [225, 275, 325, 375, 425, 475, 525];

            foreach (var spec in specs)
            {
                if (TryBannerImage($"UIGraphics/NghUI/Filter{spec.ButtonName}Btn.bmp") is { } buttonImg)
                {
                    _filterButtons.Add(SimsBitmapFont.SharpTextEnabled
                        ? SimsVectorUiKit.ToOverlayImage(SvgIconRenderer.RenderFilterDiscStrip(
                            $"NghUI.filter_{spec.ButtonName}",
                            (int)buttonImg.Size.Width / 4,
                            (int)buttonImg.Size.Height))
                        : buttonImg);
                }
                if (TryBannerImage($"UIGraphics/CPanel/{spec.MarkerName}.bmp") is { } markerImg)
                {
                    _filterMarkers[spec.Mask] = SimsBitmapFont.SharpTextEnabled
                        ? SimsVectorUiKit.ToOverlayImage(SvgIconRenderer.RenderFilterMarkerStrip(
                            $"NghUI.marker_{spec.ButtonName}",
                            (int)markerImg.Size.Width / 3,
                            (int)markerImg.Size.Height))
                        : markerImg;
                }
            }
        }

        _customMap = manifest.BackgroundResource.EndsWith("/Map/NScreen.bmp", StringComparison.OrdinalIgnoreCase);
        if (!_customMap && manifest.Mode is 1 or 2 or 3 or 4)
        {
            foreach (int idx in new[] { 1, 2, 3 })
            {
                var frame = TryBannerImage($"UIGraphics/Nbhd/ness0{idx}.bmp")
                    ?? TryBannerImage($"UIGraphics/Community/ness0{idx}.bmp");
                if (frame is not { } validFrame)
                {
                    _nessieFrames.Clear();
                    break;
                }
                _nessieFrames.Add(validFrame);
            }
        }
        else if (manifest.Mode == 5)
        {
            for (int i = 0; i < 18; i++)
            {
                if (TryBannerImage($"UIGraphics/Studiotown/Nhood_superstar_car{i}.bmp") is { } carImg)
                    _carFrames.Add(carImg);
                else
                {
                    _carFrames.Clear();
                    break;
                }
            }
        }
        else if (manifest.Mode == 7)
        {
            for (int i = 1; i <= 16; i++)
            {
                OriginalGameplayOverlay.Image? loadedBalloon = null;
                try
                {
                    var bitmap = new SimsBitmap(content.Read($"UIGraphics/Magicland/Nhood_balloon{i}.bmp"));
                    if (bitmap.Width == 64 && bitmap.Height == 64)
                    {
                        var padded = new byte[66 * 66 * 4];
                        for (int p = 0; p < padded.Length; p += 4)
                        {
                            padded[p] = 255;
                            padded[p + 1] = 0;
                            padded[p + 2] = 255;
                            padded[p + 3] = 255;
                        }
                        for (int y = 0; y < 64; y++)
                            Buffer.BlockCopy(bitmap.Rgba, y * 64 * 4, padded, ((y + 1) * 66 + 1) * 4, 64 * 4);
                        loadedBalloon = OriginalGameplayOverlay.CreateImage(device, 66, 66, padded, magenta: true);
                    }
                    else
                    {
                        loadedBalloon = OriginalGameplayOverlay.CreateImage(device, bitmap.Width, bitmap.Height, bitmap.Rgba, magenta: true);
                    }
                }
                catch
                {
                    loadedBalloon = null;
                }
                if (loadedBalloon is { } balloonImg)
                    _balloonFrames.Add(balloonImg);
                else
                {
                    _balloonFrames.Clear();
                    break;
                }
            }
        }

        _vacationMark = TryBannerImage(manifest.Mode == 3
            ? "UIGraphics/VIsland/no_vacancy.bmp"
            : "UIGraphics/VIsland/vacationlogosmall.bmp");

        var uiStrings = new OriginalUIStrings(content);
        var actions = BannerActionExtensions.ActionsForMapMode(manifest.Mode);
        var tips = new Dictionary<BannerAction, string>();
        var installed = new HashSet<BannerAction>();

        foreach (var action in actions)
        {
            bool present = true;
            if (action.RequiredPackFolder() is { } packFolder)
            {
                string packPath = Path.Combine(content.Root, packFolder);
                present = Directory.Exists(packPath) || File.Exists(packPath);
            }
            if (present)
                installed.Add(action);

            if (action is BannerAction.Mods or BannerAction.Neighborhoods)
            {
                tips[action] = action.FallbackTooltip();
            }
            else if (!present && action.MissingPackTooltipIndex() is int missingIdx)
            {
                tips[action] = uiStrings.MissingPackTip(missingIdx, "Please purchase the expansion pack to use this");
            }
            else
            {
                tips[action] = action == BannerAction.ReturnHome
                    ? uiStrings.ReturnTip(action.FallbackTooltip())
                    : uiStrings.NeighborhoodButtonTip(action.TooltipIndex(), action.FallbackTooltip());
            }
        }

        _bannerTooltips = tips;
        _installedBannerActions = installed;
        RebuildBannerChrome(manifest.Mode);

        if (manifest.SchemaVersion != 2 || manifest.Mode <= 0 || manifest.CanvasWidth != 800 || manifest.CanvasHeight != 600
            || !float.IsFinite(manifest.Scale) || manifest.Scale <= 0 || manifest.Scale > 4
            || manifest.Entries.Count > 256 || manifest.FrameDuration <= 0 || manifest.FrameDuration > 600
            || manifest.AnimationLayers.Count > 16
            || manifest.Entries.Select(static e => e.House).Distinct().Count() != manifest.Entries.Count)
        {
            throw new ContentError("Invalid neighborhood manifest");
        }

        string root = LotScene.ResolveRealPath(sessionPath);
        _sessionRoot = root;

        byte[] backgroundData;
        if (manifest.BackgroundImagePath is { } bgPath)
        {
            string resolvedBg = ResolveSessionFile(bgPath)
                ?? throw new ContentError("Plugin background escapes session");
            backgroundData = File.ReadAllBytes(resolvedBg);
        }
        else
        {
            backgroundData = content.Read(manifest.BackgroundResource);
        }

        var backgroundBitmap = new SimsBitmap(backgroundData);
        if (backgroundBitmap.Width != manifest.CanvasWidth || backgroundBitmap.Height != manifest.CanvasHeight)
            throw new ContentError("Neighborhood background dimensions differ from its manifest");

        byte[] backgroundPixels = (byte[])backgroundBitmap.Rgba.Clone();
        bool supportsExtendedBackdrop = ExtendedNeighborhoodBackdrop.Supports(content, manifest.BackgroundResource);
        SimsBitmap? rawBaseForWaves = manifest.AnimationLayers.Count > 0 && (supportsExtendedBackdrop || manifest.BackgroundImagePath is not null)
            ? new SimsBitmap(content.Read(manifest.BackgroundResource))
            : null;
        var rawLayerBitmaps = new SimsBitmap[manifest.AnimationLayers.Count][];
        var layerOffsets = new (int Ox, int Oy)[manifest.AnimationLayers.Count];
        for (int layerIdx = 0; layerIdx < manifest.AnimationLayers.Count; layerIdx++)
        {
            var layer = manifest.AnimationLayers[layerIdx];
            if (!float.IsFinite(layer.PositionX) || !float.IsFinite(layer.PositionY)
                || layer.FrameResources.Count == 0 || layer.FrameResources.Count > 32)
            {
                throw new ContentError("Invalid neighborhood animation layer");
            }

            int ox = (int)Math.Round(layer.PositionX, MidpointRounding.AwayFromZero);
            int oy = (int)Math.Round(layer.PositionY, MidpointRounding.AwayFromZero);
            var rawBitmaps = new SimsBitmap[layer.FrameResources.Count];
            for (int frameIdx = 0; frameIdx < layer.FrameResources.Count; frameIdx++)
            {
                var bitmap = new SimsBitmap(content.Read(layer.FrameResources[frameIdx]));
                if (bitmap.Width > 4096 || bitmap.Height > 4096)
                    throw new ContentError("Neighborhood animation frame exceeds 4096 pixels");
                rawBitmaps[frameIdx] = bitmap;
            }
            rawLayerBitmaps[layerIdx] = rawBitmaps;
            layerOffsets[layerIdx] = (ox, oy);

            var firstBmp = rawBitmaps[0];
            bool hasPluginBg = manifest.BackgroundImagePath is not null
                && rawBaseForWaves is not null
                && rawBaseForWaves.Width == backgroundBitmap.Width
                && rawBaseForWaves.Height == backgroundBitmap.Height;
            for (int y = 0; y < firstBmp.Height; y++)
            {
                int dy = oy + y;
                if (dy < 0 || dy >= backgroundBitmap.Height)
                    continue;
                for (int x = 0; x < firstBmp.Width; x++)
                {
                    int dx = ox + x;
                    if (dx < 0 || dx >= backgroundBitmap.Width)
                        continue;
                    int src = (y * firstBmp.Width + x) * 4;
                    byte r = firstBmp.Rgba[src], g = firstBmp.Rgba[src + 1], b = firstBmp.Rgba[src + 2];
                    if (r >= 180 && g <= 70 && b >= 180)
                        continue;
                    int dst = (dy * backgroundBitmap.Width + dx) * 4;
                    if (hasPluginBg && rawBaseForWaves is not null)
                    {
                        backgroundPixels[dst] = (byte)Math.Clamp(backgroundPixels[dst] + (r - rawBaseForWaves.Rgba[dst]), 0, 255);
                        backgroundPixels[dst + 1] = (byte)Math.Clamp(backgroundPixels[dst + 1] + (g - rawBaseForWaves.Rgba[dst + 1]), 0, 255);
                        backgroundPixels[dst + 2] = (byte)Math.Clamp(backgroundPixels[dst + 2] + (b - rawBaseForWaves.Rgba[dst + 2]), 0, 255);
                    }
                    else
                    {
                        backgroundPixels[dst] = r;
                        backgroundPixels[dst + 1] = g;
                        backgroundPixels[dst + 2] = b;
                    }
                    backgroundPixels[dst + 3] = 255;
                }
            }
        }

        int neighborhoodNumber = manifest.Neighborhood ?? 1;
        ExtendedNeighborhoodBackdrop.WaterScratch? waterScratch = null;
        ExtendedNeighborhoodBackdrop.Result? extendedBackground = supportsExtendedBackdrop
            ? ExtendedNeighborhoodBackdrop.TryCreate(
                content,
                device,
                manifest.BackgroundResource,
                backgroundPixels,
                backgroundBitmap.Width,
                backgroundBitmap.Height,
                out waterScratch,
                clientPlugins,
                neighborhoodNumber,
                manifest.Mode)
            : null;
        if (clientPlugins is { HasClientPlugins: true })
        {
            clientPlugins.TransformNeighborhoodTexture(
                new PluginNeighborhoodTexture("background", manifest.BackgroundResource, backgroundBitmap.Width, backgroundBitmap.Height, manifest.Mode),
                backgroundPixels);
        }

        Animation BuildClassicLayerAnimation(Manifest.AnimationLayer layer, SimsBitmap[] rawBitmaps)
        {
            var frames = new OriginalGameplayOverlay.Image[rawBitmaps.Length];
            for (int frameIdx = 0; frameIdx < rawBitmaps.Length; frameIdx++)
            {
                var bitmap = rawBitmaps[frameIdx];
                frames[frameIdx] = OriginalGameplayOverlay.CreateImage(device, bitmap.Width, bitmap.Height, bitmap.Rgba, magenta: true);
            }
            return new Animation(new CGPoint(layer.PositionX, layer.PositionY), frames);
        }

        var animations = new Animation[manifest.AnimationLayers.Count];
        for (int layerIdx = 0; layerIdx < manifest.AnimationLayers.Count; layerIdx++)
        {
            var layer = manifest.AnimationLayers[layerIdx];
            var rawBitmaps = rawLayerBitmaps[layerIdx];
            var (ox, oy) = layerOffsets[layerIdx];

            bool waterOom = false;
            if (extendedBackground is not null
                && waterScratch is not null
                && rawBitmaps.Length > 1
                && rawBaseForWaves is not null
                && ExtendedNeighborhoodBackdrop.TryCreateExtendedWaterFrames(
                    device,
                    waterScratch,
                    rawBaseForWaves,
                    rawBitmaps,
                    ox,
                    oy,
                    out waterOom) is { } extendedFrames)
            {
                animations[layerIdx] = new Animation(
                    new CGPoint(ExtendedNeighborhoodBackdrop.LogicalOffsetX, ExtendedNeighborhoodBackdrop.LogicalOffsetY),
                    extendedFrames);
            }
            else if (extendedBackground is not null
                && waterScratch is not null
                && rawBitmaps.Length == 1
                && ExtendedNeighborhoodBackdrop.TryCreateStaticForegroundLayer(waterScratch, rawBitmaps[0], ox, oy) is { } fgLayer)
            {
                animations[layerIdx] = new Animation(fgLayer.Position, [fgLayer.Image]);
            }
            else
            {
                if (waterOom)
                {
                    extendedBackground = null;
                    waterScratch = null;
                    for (int prev = 0; prev < layerIdx; prev++)
                    {
                        animations[prev] = BuildClassicLayerAnimation(manifest.AnimationLayers[prev], rawLayerBitmaps[prev]);
                    }
                }
                animations[layerIdx] = BuildClassicLayerAnimation(layer, rawBitmaps);
            }
        }
        _extendedBackground = extendedBackground;
        _animations = animations;

        _outerFill = OriginalGameplayOverlay.CreateImage(device, 1, 1, [0, 50, 0, 255]);
        string[] largeBackCandidates = manifest.Mode switch
        {
            5 => ["UIGraphics/Studiotown/largeback.bmp", "UIGraphics/Downtown/largeback.bmp", "UIGraphics/Magicland/largeback.bmp"],
            7 => ["UIGraphics/Magicland/largeback.bmp", "UIGraphics/Downtown/largeback.bmp", "UIGraphics/Studiotown/largeback.bmp"],
            _ => ["UIGraphics/Downtown/largeback.bmp", "UIGraphics/Studiotown/largeback.bmp", "UIGraphics/Magicland/largeback.bmp"]
        };

        OriginalGameplayOverlay.Image? loadedLargeBack = null;
        foreach (string path in largeBackCandidates)
        {
            try
            {
                var bmp = new SimsBitmap(content.Read(path));
                if (bmp.Width >= 64 && bmp.Height >= 64)
                {
                    int fh = bmp.Height;
                    int sx = Math.Min(32, bmp.Width - 1);
                    byte[] cleanFrame = new byte[64 * fh * 4];
                    for (int y = 0; y < fh; y++)
                    {
                        int sy = Math.Clamp(y, 16, Math.Max(16, fh - 17));
                        int src = (sy * bmp.Width + sx) * 4;
                        byte r = bmp.Rgba[src], g = bmp.Rgba[src + 1], b = bmp.Rgba[src + 2];
                        for (int x = 0; x < 64; x++)
                        {
                            int dst = (y * 64 + x) * 4;
                            cleanFrame[dst] = r;
                            cleanFrame[dst + 1] = g;
                            cleanFrame[dst + 2] = b;
                            cleanFrame[dst + 3] = 255;
                        }
                    }
                    loadedLargeBack = OriginalGameplayOverlay.CreateImage(device, 64, fh, cleanFrame);
                }
                else
                {
                    loadedLargeBack = OriginalGameplayOverlay.CreateImage(device, bmp.Width, bmp.Height, bmp.Rgba);
                }
                break;
            }
            catch
            {
            }
        }
        _largeBackground = loadedLargeBack;
        Background = OriginalGameplayOverlay.CreateImage(device, backgroundBitmap.Width, backgroundBitmap.Height, backgroundPixels);

        Mode = manifest.Mode;
        Neighborhood = manifest.Neighborhood ?? 1;
        _neighborhoodNumberImage = null;

        Neighborhoods = (manifest.Neighborhoods ?? [Neighborhood])
            .Where(static n => n is >= 1 and <= 99)
            .ToArray();

        var townNames = new Dictionary<int, string>();
        if (manifest.NeighborhoodNames is not null)
        {
            foreach (var (key, value) in manifest.NeighborhoodNames)
            {
                if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num) && value is not null)
                    townNames[num] = value.Length > 40 ? value[..40] : value;
            }
        }
        _townNames = townNames;

        var visibleEntries = manifest.Entries.Where(static e => e.House != 99).ToArray();
        _entries = visibleEntries;
        Families = manifest.Families ?? [];
        Imports = (manifest.Imports ?? []).Take(256).ToArray();
        _importEnabled = manifest.ImportEnabled ?? false;
        _savedTravelFilter = manifest.TravelFilter ?? 2;
        _canvasWidth = manifest.CanvasWidth;
        _canvasHeight = manifest.CanvasHeight;
        _houseScale = manifest.Scale;
        _projectMap = manifest.Entries.Any(e => e.Footprint != null);
        _pulsate = manifest.Pulsate;
        _frameDuration = manifest.FrameDuration / 60.0;
        Music = manifest.Music;
        AmbientSound = manifest.AmbientSound;

        var houses = new House[visibleEntries.Length];
        for (int entryIdx = 0; entryIdx < visibleEntries.Length; entryIdx++)
        {
            var entry = visibleEntries[entryIdx];
            if (entry.House is < 0 or > 100
                || !float.IsFinite(entry.X) || !float.IsFinite(entry.Y)
                || entry.ClosedImageWidth <= 0 || entry.ClosedImageHeight <= 0
                || entry.OpenImageWidth <= 0 || entry.OpenImageHeight <= 0
                || entry.ClosedImageWidth > 2048 || entry.ClosedImageHeight > 2048
                || entry.OpenImageWidth > 2048 || entry.OpenImageHeight > 2048)
            {
                throw new ContentError("Invalid neighborhood house entry");
            }

            var closedBitmap = ReadHouseBitmap(entry.ClosedImagePath, entry.ClosedImageWidth, entry.ClosedImageHeight);
            var openBitmap = ReadHouseBitmap(entry.OpenImagePath, entry.OpenImageWidth, entry.OpenImageHeight);
            byte[] closedRgba = closedBitmap.Rgba;
            byte[] openRgba = openBitmap.Rgba;
            if (clientPlugins is { HasClientPlugins: true })
            {
                closedRgba = (byte[])closedRgba.Clone();
                openRgba = (byte[])openRgba.Clone();
                clientPlugins.TransformNeighborhoodTexture(
                    new PluginNeighborhoodTexture("lotClosed", entry.ClosedImagePath, closedBitmap.Width, closedBitmap.Height, manifest.Mode, entry.X, entry.Y, manifest.Scale),
                    closedRgba);
                clientPlugins.TransformNeighborhoodTexture(
                    new PluginNeighborhoodTexture("lotOpen", entry.OpenImagePath, openBitmap.Width, openBitmap.Height, manifest.Mode, entry.X, entry.Y, manifest.Scale),
                    openRgba);
            }
            var closed = OriginalGameplayOverlay.CreateImage(device, closedBitmap.Width, closedBitmap.Height, closedRgba, magenta: true);
            var open = OriginalGameplayOverlay.CreateImage(device, openBitmap.Width, openBitmap.Height, openRgba, magenta: true);

            double width = entry.ClosedImageWidth / (double)manifest.Scale;
            double height = entry.ClosedImageHeight / (double)manifest.Scale;
            var hitRect = new CGRect(entry.X - width / 2.0, entry.Y - height / 2.0, width, height);

            var memberImages = entry.MemberImages ?? [];
            int memberCount = Math.Min(8, memberImages.Count);
            var memberPortraits = new OriginalGameplayOverlay.Image?[memberCount];
            for (int m = 0; m < memberCount; m++)
            {
                if (memberImages[m] is not { } memberPath)
                    continue;
                try
                {
                    var bmp = ReadHouseBitmap(memberPath, width: null, height: null);
                    memberPortraits[m] = OriginalGameplayOverlay.CreateImage(device, bmp.Width, bmp.Height, bmp.Rgba, magenta: true);
                }
                catch
                {
                    memberPortraits[m] = null;
                }
            }

            OriginalGameplayOverlay.Image? highlight = null;
            if (entry.Footprint is [> 0 and <= 512, > 0 and <= 512] dimensions)
            {
                int w = dimensions[0] + dimensions[1], h = (w + 1) / 2;
                hitRect = new CGRect(entry.X - w * .5, entry.Y - h * .5, w, h);
                var pixels = new byte[w * h * 4];
                for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    double distance = LotInset(dimensions, i + .5 - w * .5, j + .5 - h * .5);
                    if (distance < 0) continue;
                    int at = (j * w + i) * 4;
                    pixels[at] = entry.Residential ? (byte)119 : (byte)105;
                    pixels[at + 1] = entry.Residential ? (byte)255 : (byte)201;
                    pixels[at + 2] = entry.Residential ? (byte)113 : (byte)255;
                    pixels[at + 3] = distance < 2.5 ? (byte)232 : (byte)60;
                }
                highlight = OriginalGameplayOverlay.CreateImage(device, w, h, pixels);
            }
            houses[entryIdx] = new House(entry, closed, open, hitRect, memberPortraits) { Highlight = highlight };
        }
        _houses = houses;
        _housesBackToFront = houses
            .OrderBy(static h => h.Entry.Y)
            .ThenBy(static h => h.Entry.X)
            .ThenBy(static h => h.Entry.House)
            .ToArray();
    }

    public static int? NeighborhoodAfter(int current, IReadOnlyList<int> installed, bool forward)
    {
        ArgumentNullException.ThrowIfNull(installed);
        int[] sorted = installed.Distinct().OrderBy(static x => x).ToArray();
        if (sorted.Length <= 1)
            return null;

        int index = Array.IndexOf(sorted, current);
        if (index < 0)
            return sorted[0];

        return sorted[(index + (forward ? 1 : sorted.Length - 1)) % sorted.Length];
    }

    public static int? ModeForDialogKind(byte kind) => NeighborhoodTravel.ModeForDialogKind(kind);

    private string? ResolveSessionFile(string path) =>
        ResolveSessionFileInRoot(_sessionRoot, path);

    private static string? ResolveSessionFileInRoot(string sessionRoot, string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;

        string candidate = Path.IsPathRooted(path)
            ? path
            : Path.Combine(sessionRoot, path);
        string resolved = LotScene.ResolveRealPath(candidate);
        StringComparison cmp = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        string rootPrefix = sessionRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(rootPrefix, cmp))
            return null;

        var info = new FileInfo(resolved);
        if (!info.Exists || (info.Attributes & FileAttributes.ReparsePoint) != 0)
            return null;

        return resolved;
    }

    private SimsBitmap ReadHouseBitmap(string path, int? width, int? height)
    {
        string file = ResolveSessionFile(path)
            ?? throw new ContentError("Neighborhood house image escapes its session or exceeds 4 MiB");
        var info = new FileInfo(file);
        if (info.Length > 4 * 1024 * 1024)
            throw new ContentError("Neighborhood house image escapes its session or exceeds 4 MiB");

        var bitmap = new SimsBitmap(File.ReadAllBytes(file));
        bool validWidth = width is int expectedW ? bitmap.Width == expectedW : bitmap.Width <= 64;
        bool validHeight = height is int expectedH ? bitmap.Height == expectedH : bitmap.Height <= 64;
        if (!validWidth || !validHeight)
            throw new ContentError("Neighborhood house image dimensions differ from its manifest");

        return bitmap;
    }

    private static double LotInset(int[] dimensions, double x, double y) =>
        Math.Min(dimensions[0] - Math.Abs(x - 2 * y), dimensions[1] - Math.Abs(x + 2 * y));

    private double TopChromeY(double top, double factor) =>
        _projectMap ? top - 60 * factor : _extendedBackground is { OffsetY: < 0 } ? 0.0 : top;

    private (double Left, double Top, double Factor) Transform(CGSize canvas, float uiScale = 1f)
    {
        _ = uiScale;
        double w = _canvasWidth;
        double h = _canvasHeight + (_projectMap ? 60 : 0);
        double fit = Math.Max(0.001, Math.Min(canvas.Width / w, canvas.Height / h));
        double factor = _extendedBackground is { } ext && (ext.Width > w || ext.Height > h)
            ? Math.Max(fit, Math.Max(canvas.Width / ext.Width, canvas.Height / ext.Height))
            : fit;
        double left = (canvas.Width - w * factor) / 2.0;
        double top = (canvas.Height - h * factor) / 2.0 + (_projectMap ? 60 * factor : 0);
        return (left, top, factor);
    }

    private CGPoint Logical(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        var (left, top, factor) = Transform(canvas, uiScale);
        return new CGPoint((point.X - left) / factor, (point.Y - top) / factor);
    }

    public void UpdateHover(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        var logical = Logical(point, canvas, uiScale);
        var bounds = new CGRect(0, 0, _canvasWidth, _canvasHeight);
        if (!bounds.Contains(logical))
        {
            HoveredHouse = null;
            return;
        }

        int? bestHouse = null;
        double bestDistSq = double.PositiveInfinity;
        foreach (var house in _housesBackToFront)
        {
            if (!house.HitRect.Contains(logical))
                continue;
            double dx = logical.X - house.HitRect.MidX;
            double dy = logical.Y - house.HitRect.MidY;
            if (house.Highlight != null && LotInset(house.Entry.Footprint!, dx, dy) < 0) continue;
            double distSq = dx * dx + dy * dy;
            if (distSq <= bestDistSq)
            {
                bestDistSq = distSq;
                bestHouse = house.Entry.House;
            }
        }
        HoveredHouse = bestHouse;
    }

    private bool IsCommunityLot(Manifest.Entry entry) =>
        entry.Community == true
        || (!entry.Residential && (
            (Mode == 2 && entry.House is >= 21 and <= 30) ||
            (Mode == 3 && entry.House is >= 40 and <= 49) ||
            (Mode == 5 && entry.House is >= 81 and <= 89)));

    public void EnableTravelFilter()
    {
        if (Mode is not (2 or 3 or 4 or 5 or 7) ||
            _filterToolbar is null ||
            _filterMasks.Count == 0 ||
            _filterButtons.Count != _filterMasks.Count)
        {
            return;
        }

        int residentialMask = Mode == 4 ? OldTownResidentialMask : 0;
        int[] communityFlags = _entries
            .Where(IsCommunityLot)
            .Select(static e => e.FilterFlags ?? 0)
            .Select(flags => flags & ~residentialMask)
            .ToArray();
        _travelFilter = new ModeTravelFilter(
            _filterMasks,
            _filterPositions,
            communityFlags,
            _savedTravelFilter,
            residentialMask,
            _entries.Any(IsVisitableHome));
    }

    // In the Old Town map the house button (last one) shows the residential lots with a family that the
    // travelling household can visit, instead of staying disabled.
    private const int OldTownResidentialMask = 0x01;

    // The household's own home, so it isn't offered as a lot to visit.
    public int? TravelHomeHouse { get; set; }

    private bool IsVisitableHome(Manifest.Entry entry) =>
        Mode is 1 or 4 && entry.Residential && entry.Occupied && !IsCommunityLot(entry) &&
        entry.House is (> 0 and < 20) or (>= 50 and <= 80) or (>= 90 and <= 92) && entry.House != TravelHomeHouse;

    public bool IsVisitableHomeLot(int house) => FindEntry(house) is { } entry && IsVisitableHome(entry);

    public bool ShowZones { get; set; }
    public bool MovingLots { get; private set; }
    private House? _movingHouse;

    public void MoveLots(bool enabled)
    {
        MovingLots = enabled;
        _movingHouse = null;
    }

    public void MoveLotClick(CGPoint point, CGSize canvas, float scale)
    {
        if (_movingHouse is not { } house)
        {
            int? id = HouseAt(point, canvas, scale);
            _movingHouse = _houses.FirstOrDefault(item => item.Entry.House == id);
            return;
        }
        var target = Logical(point, canvas, scale);
        var rect = house.HitRect;
        double x = target.X - rect.Width / 2, y = target.Y - rect.Height / 2;
        if (x < 0 || y < 0 || x + rect.Width > _canvasWidth || y + rect.Height > _canvasHeight) return;
        house.Entry = house.Entry with { X = (float)target.X, Y = (float)target.Y };
        house.HitRect = new CGRect(x, y, rect.Width, rect.Height);
        _housesBackToFront = _houses.OrderBy(h => h.Entry.Y).ThenBy(h => h.Entry.X).ThenBy(h => h.Entry.House).ToArray();
        _movingHouse = null;
        UpdateHover(point, canvas, scale);
    }

    private OriginalGameplayOverlay.Image ZoneOutline(House house)
    {
        if (house.Highlight is { } existing) return existing;
        if (house.Zone is { } cached) return cached;
        int w = Math.Clamp((int)house.HitRect.Width, 4, 1024);
        int h = Math.Clamp((int)house.HitRect.Height, 4, 1024);
        var pixels = new byte[w * h * 4];
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            double d = 1 - Math.Abs((2.0 * i + 1) / w - 1) - Math.Abs((2.0 * j + 1) / h - 1);
            if (d < 0 || d * h > 4) continue;
            int k = (j * w + i) * 4;
            pixels[k] = 110;
            pixels[k + 1] = house.Entry.Residential ? (byte)255 : (byte)201;
            pixels[k + 2] = house.Entry.Residential ? (byte)113 : (byte)255;
            pixels[k + 3] = 232;
        }
        var image = OriginalGameplayOverlay.CreateImage(_device, w, h, pixels);
        house.Zone = image;
        return image;
    }

    public bool SetTravelFilter(int number)
    {
        if (number == 0)
        {
            _travelFilter = null;
            return true;
        }
        var previous = _travelFilter;
        if (_travelFilter == null) EnableTravelFilter();
        if (_travelFilter == null || !_travelFilter.IsEnabled(number - 1))
        {
            _travelFilter = previous;
            return false;
        }
        _travelFilter.Select(number - 1);
        return true;
    }

    public int? TravelFilterMode => _travelFilter?.SelectedMask;
    public int AvailableTravelFilterMask => _travelFilter?.AvailableMask ?? 0;

    public bool TriggerNessie(double? time = null)
    {
        if (Mode is not (1 or 2 or 3 or 4) || _nessieFrames.Count != 3 || _nessie.Active)
            return false;
        _nessie.Active = true;
        _nessie.StartedAt = time ?? MonotonicNowSeconds();
        if (Mode is 1 or 4)
        {
            _nessie.StartX = 0x76;
            _nessie.StartY = 0x207;
            _nessie.StopX = 0x3c;
        }
        else
        {
            _nessie.StartX = 0x213;
            _nessie.StartY = 0x1b6;
            _nessie.StopX = 0x159;
        }
        PlaySound?.Invoke("nessie_sfx");
        return true;
    }

    public bool TriggerCars(int speed = 1, int count = 1)
    {
        if (Mode != 5 || _carFrames.Count == 0 || _carsActive)
            return false;
        _carsActive = true;
        _carsSpeed = Math.Clamp(speed, 1, 2);
        _carsStartedAt = MonotonicNowSeconds();
        _cars.Clear();
        int clampedCount = Math.Clamp(count, 1, 20);
        // 6 lanes matching FUN_00567c7e (00567c7e.c:24-53)
        float[] startXs = [806f, 806f, 806f, 606f, 606f, 606f];
        float[] startYs = [468f, 480f, 492f, 538f, 574f, 610f];
        float[] dxs = [-24f, -24f, -24f, 24f, 24f, 24f];
        float[] dys = [8f, 8f, 8f, -8f, -8f, -8f];
        for (int lane = 0; lane < 6; lane++)
        {
            for (int c = 0; c < clampedCount; c++)
            {
                float step = c * 1.5f;
                _cars.Add(new CarAgent
                {
                    X = startXs[lane] + dxs[lane] * step,
                    Y = startYs[lane] + dys[lane] * step,
                    Dx = dxs[lane],
                    Dy = dys[lane],
                    SpriteIndex = (lane * 3 + c) % _carFrames.Count
                });
            }
        }
        return true;
    }

    public bool ClickTravelFilter(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        if (_travelFilter is null || TravelFilterIndex(point, canvas, uiScale) is not int index)
            return false;

        _travelFilter.Select(index);
        return true;
    }

    private int? TravelFilterIndex(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        if (_travelFilter is null)
            return null;

        var (left, top, factor) = Transform(canvas, uiScale);
        double chromeTop = TopChromeY(top, factor);
        var logical = new CGPoint((point.X - left) / factor, (point.Y - chromeTop) / factor);
        var positions = _travelFilter.Positions;
        for (int i = 0; i < positions.Count; i++)
        {
            if (new CGRect(positions[i], 20, 50, 52).Contains(logical))
                return i;
        }
        return null;
    }

    public int? HouseAt(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        UpdateHover(point, canvas, uiScale);
        return HoveredHouse;
    }

    public bool CanCreateHousehold(int house) =>
        (Mode == 1 || Mode == 7) && FindEntry(house)?.AvailableForCreation == true;

    public bool IsOnVacation(int house) =>
        FindEntry(house)?.OnVacation == true;

    public OriginalFamilyPickerOverlay.Family? Occupant(int house)
    {
        if (FindEntry(house) is not { Occupied: true, Residential: true } entry)
            return null;

        return new OriginalFamilyPickerOverlay.Family(
            Id: 0,
            Name: entry.FamilyName ?? string.Empty,
            Budget: 0,
            NetWorth: entry.FamilyNetWorth ?? 0,
            Friends: entry.FamilyFriends ?? 0,
            Members: [],
            MemberProfiles: entry.MemberProfiles,
            MemberThumbnails: ThumbnailData(entry.MemberImages));
    }

    public void SetEvictMode(bool value)
    {
        EvictMode = value;
        _rolloverCache = null;
    }

    public void SetMovingInFamily(OriginalFamilyPickerOverlay.Family? value)
    {
        MovingInFamily = value;
        _rolloverCache = null;
    }

    public void SetRezoneMode(bool value)
    {
        RezoneMode = value;
        _rolloverCache = null;
    }

    private void RebuildBannerChrome(int mode)
    {
        bool vectorEnabled = SimsBitmapFont.SharpTextEnabled;
        _builtVectorBanner = vectorEnabled;
        int vectorScale = vectorEnabled ? 4 : 1;

        var actions = BannerActionExtensions.ActionsForMapMode(mode);
        string bannerResPath = mode == 1 ? "UIGraphics/NghUI/banner_neighborhood.bmp" : "UIGraphics/NghUI/banner_downtown.bmp";
        bool bannerOverriddenByMod = _content.Packs.Assets.ContainsKey(PackContentPaths.ResourceKey(bannerResPath));

        if (!bannerOverriddenByMod)
        {
            float[] collarCenters = actions
                .Where(static a => a.HasLowerCollarBulge())
                .Select(a => (float)a.Position(mode).X + a.RingCenterX1x())
                .OrderBy(static x => x)
                .ToArray();
            var renderedBar = VectorBannerRenderer.RenderBannerBar(collarCenters, vectorScale);
            _banner = OriginalGameplayOverlay.CreateImage(
                _device,
                renderedBar.PixelWidth,
                renderedBar.PixelHeight,
                renderedBar.Rgba,
                renderedBar.LogicalSize);
        }
        else
        {
            var barBmp = new SimsBitmap(_content.Read(bannerResPath));
            _banner = OriginalGameplayOverlay.CreateImage(_device, barBmp.Width, barBmp.Height, barBmp.Rgba, magenta: true);
        }

        var sheets = new Dictionary<BannerAction, OriginalGameplayOverlay.Image>();
        foreach (var action in actions)
        {
            if (_customMap && action == BannerAction.Credits) continue;
            string resPath = action.Resource(mode);
            bool modOverridden = action is not (BannerAction.Mods or BannerAction.Neighborhoods)
                && _content.Packs.Assets.ContainsKey(PackContentPaths.ResourceKey(resPath));
            string? stem = action.VectorSvgStem();

            if (!modOverridden && stem is not null && (vectorEnabled || action is BannerAction.Mods or BannerAction.Neighborhoods) && VectorBannerRenderer.HasEmbeddedSvg(stem))
            {
                var raster = action == BannerAction.SimsLogo
                    ? VectorBannerRenderer.RenderSimsLogo(vectorScale)
                    : VectorBannerRenderer.RenderButtonStrip(stem, action.VectorButtonKind(), action.RingCenterX1x(), vectorScale);
                sheets[action] = OriginalGameplayOverlay.CreateImage(
                    _device,
                    raster.PixelWidth,
                    raster.PixelHeight,
                    raster.Rgba,
                    raster.LogicalSize);
            }
            else
            {
                var bmp = new SimsBitmap(_content.Read(resPath));
                sheets[action] = OriginalGameplayOverlay.CreateImage(_device, bmp.Width, bmp.Height, bmp.Rgba, magenta: true);
            }
        }

        _bannerButtons = sheets;
        _neighborhoodNumberImage = null;
    }

    public void SetTownName(int neighborhood, string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
            _townNames[neighborhood] = name.Length > 40 ? name[..40] : name;
        _bannerTip = null;
    }

    public void ClearTextCaches()
    {
        _rolloverCache = null;
        _bannerTip = null;
        if (_builtVectorBanner != SimsBitmapFont.SharpTextEnabled || Mode == 1)
        {
            RebuildBannerChrome(Mode);
        }
    }

    public bool IsBulldozed(int house) => FindEntry(house)?.Bulldozed == true;

    public bool HasLot(int house) => FindEntry(house) is not null;

    public int ZoningIndex(int house) => FindEntry(house)?.Residential == true ? 0 : 1;

    public int? StateClass(int house)
    {
        if (FindEntry(house) is not { } entry)
            return null;
        return IsCommunityLot(entry) ? 2 : entry.Residential ? 1 : null;
    }

    public int? Price(int house) => FindEntry(house)?.Price;

    public IReadOnlyList<int> VacantResidentialLots =>
        (Mode == 1 || Mode == 7)
            ? _entries.Where(static e => e.Residential && !e.Occupied).Select(static e => e.House).OrderBy(static h => h).ToArray()
            : [];

    public bool IsVacantResidential(int house) =>
        (Mode == 1 || Mode == 7) && FindEntry(house) is { Residential: true, Occupied: false };

    private Manifest.Entry? FindEntry(int house)
    {
        foreach (var entry in _entries)
        {
            if (entry.House == house)
                return entry;
        }
        return null;
    }

    public string? RolloverText(int house)
    {
        if (FindEntry(house) is not { } entry)
            return null;

        LotPopupIndex.Zoning zoning = IsCommunityLot(entry)
            ? LotPopupIndex.Zoning.Community
            : entry.Residential
                ? LotPopupIndex.Zoning.Residential
                : LotPopupIndex.Zoning.Unlisted;

        LotPopupIndex.Mode popupMode = _travelFilter is not null && !IsVisitableHome(entry)
            ? LotPopupIndex.Mode.Visit
            : EvictMode
                ? LotPopupIndex.Mode.Evict
                : RezoneMode
                    ? LotPopupIndex.Mode.Rezone
                    : MovingInFamily is not null
                        ? LotPopupIndex.Mode.MoveIn
                        : LotPopupIndex.Mode.Browse;

        int price = entry.Price ?? 0;
        bool canAffordLot = false;
        if (MovingInFamily is { } family)
        {
            if (price <= family.Budget)
            {
                if (entry.House is >= 90 and <= 92)
                {
                    int requiredMagiCoins = entry.House == 91 ? 150 : 100;
                    canAffordLot = (family.MagiCoins ?? 0) >= requiredMagiCoins;
                }
                else
                {
                    canAffordLot = true;
                }
            }
        }

        int index = LotPopupIndex.Index(
            popupMode,
            zoning,
            entry.TutorialHouse == true,
            entry.Occupied,
            entry.LotHasHouse == true,
            canAffordLot);

        string Template(int idx) =>
            _strings.NeighborhoodRollover(idx, RolloverFallbacks.GetValueOrDefault(idx, string.Empty));

        string address = OriginalUIStrings.Format(StreetTemplate(entry), [entry.House.ToString(CultureInfo.InvariantCulture)]);
        if (entry.House is >= 90 and <= 92)
        {
            string lotName = entry.PopupName ?? Template(22);
            string description = (entry.PopupDescription ?? Template(23)) + "\n ";
            string cost = OriginalUIStrings.Simoleons(price);
            string magiCost = (entry.House == 91 ? 150 : 100).ToString(CultureInfo.InvariantCulture);

            string magicBody;
            if (entry.Occupied)
            {
                string familyName = entry.FamilyName ?? string.Empty;
                string netWorth = OriginalUIStrings.Simoleons(entry.FamilyNetWorth ?? 0);
                string familyMagiCoins = (entry.FamilyCashBalance ?? 0).ToString(CultureInfo.InvariantCulture);
                string friends = (entry.FamilyFriends ?? 0).ToString(CultureInfo.InvariantCulture);
                int occIdx = popupMode == LotPopupIndex.Mode.Evict ? 35 : 34;
                magicBody = OriginalUIStrings.Format(Template(occIdx), [familyName, netWorth, familyMagiCoins, friends]);
                if (popupMode == LotPopupIndex.Mode.Visit)
                    magicBody += "\r\n" + OriginalUIStrings.Format(Template(28), [string.Empty, string.Empty]).TrimStart('\r', '\n');
            }
            else if (popupMode == LotPopupIndex.Mode.Visit)
            {
                magicBody = OriginalUIStrings.Format(Template(28), [lotName, description]);
            }
            else if (popupMode == LotPopupIndex.Mode.Rezone)
            {
                magicBody = OriginalUIStrings.Format(Template(19), [lotName, description]);
            }
            else if (popupMode == LotPopupIndex.Mode.Evict)
            {
                magicBody = OriginalUIStrings.Format(Template(entry.LotHasHouse == true ? 10 : 11), []);
            }
            else if (MovingInFamily is { } magicFam)
            {
                int requiredMagiCoins = entry.House == 91 ? 150 : 100;
                bool hasSimoleons = price <= magicFam.Budget;
                int famMagiCoins = magicFam.MagiCoins ?? 0;
                bool hasMagiCoins = famMagiCoins >= requiredMagiCoins;
                if (hasSimoleons && hasMagiCoins)
                {
                    magicBody = OriginalUIStrings.Format(Template(31), [lotName, description, cost, magiCost]);
                }
                else if (hasSimoleons)
                {
                    magicBody = OriginalUIStrings.Format(Template(36),
                        [lotName, description, cost, magiCost, magicFam.Name, famMagiCoins.ToString(CultureInfo.InvariantCulture)]);
                }
                else if (hasMagiCoins)
                {
                    magicBody = OriginalUIStrings.Format(Template(38),
                        [lotName, description, cost, magiCost, magicFam.Name, OriginalUIStrings.Simoleons(magicFam.Budget)]);
                }
                else
                {
                    magicBody = OriginalUIStrings.Format(Template(37),
                        [lotName, description, cost, magiCost, magicFam.Name, famMagiCoins.ToString(CultureInfo.InvariantCulture)]);
                }
            }
            else
            {
                magicBody = OriginalUIStrings.Format(Template(29), [lotName, description, cost, magiCost]);
            }

            return address + "\n\n" + magicBody;
        }

        var lot = new LotPopupText.Lot(
            entry.House,
            zoning,
            address,
            entry.PopupName ?? Template(22),
            entry.PopupDescription ?? Template(23),
            OriginalUIStrings.Simoleons(price),
            entry.FamilyName ?? string.Empty,
            OriginalUIStrings.Simoleons(entry.FamilyNetWorth ?? 0),
            entry.FamilyFriends ?? 0);

        LotPopupText.MovingIn? movingIn = MovingInFamily is { } fam
            ? new LotPopupText.MovingIn(
                fam.Name,
                OriginalUIStrings.Simoleons(fam.Budget),
                OriginalUIStrings.Simoleons(fam.Budget - price))
            : null;

        return LotPopupText.Text(
            index,
            popupMode == LotPopupIndex.Mode.Visit,
            lot,
            movingIn,
            Template,
            static (tpl, args) => OriginalUIStrings.Format(tpl, [.. args]));
    }

    private string StreetTemplate(Manifest.Entry entry)
    {
        int house = entry.House;
        int? index = house switch
        {
            >= 21 and <= 31 => house < 24 ? 13 : 14,
            >= 40 and <= 49 => house < 43 ? 15 : 16,
            >= 81 and <= 89 => house < 84 ? 24 : 25,
            >= 93 and <= 99 => 27,
            _ => null
        };

        if (index is int idx)
        {
            if ((house is >= 21 and <= 31 || house is >= 40 and <= 49) && entry.StreetTemplate is { } template)
                return template;
            return _strings.NeighborhoodRollover(idx, "%s Sim Lane");
        }

        return entry.StreetTemplate ?? _strings.NeighborhoodRollover(7, "%s Sim Lane");
    }

    private RolloverCard? RolloverCardForHouse(int houseNumber)
    {
        if (_rolloverCache is { } cached && cached.House == houseNumber)
            return cached;

        if (_font is not { } font || _rolloverBackground is null)
            return null;

        House? house = null;
        foreach (var candidate in _houses)
        {
            if (candidate.Entry.House == houseNumber)
            {
                house = candidate;
                break;
            }
        }
        if (house is null || RolloverText(houseNumber) is not { } text)
            return null;

        int memberCount = house.Entry.Occupied ? Math.Min(8, house.MemberPortraits.Count) : 0;
        var layout = new NeighborhoodRolloverLayout(
            text,
            font.LineHeight,
            memberCount,
            font.TextWidth,
            (paragraph, width) =>
            {
                try
                {
                    return font.WrappedLines(paragraph, width);
                }
                catch
                {
                    return [paragraph];
                }
            });

        int boxW = layout.Width;
        int boxH = layout.Height;
        if (layout.Lines.Count == 0 || boxW <= 0 || boxH <= 0)
            return null;

        var lineImages = new OriginalGameplayOverlay.Image?[layout.Lines.Count];
        for (int lineIndex = 0; lineIndex < layout.Lines.Count; lineIndex++)
        {
            string lineText = layout.Lines[lineIndex];
            if (string.IsNullOrEmpty(lineText))
                continue;
            try
            {
                lineImages[lineIndex] = OriginalGameplayOverlay.Text(lineText, font, _device, (255, 255, 255));
            }
            catch
            {
            }
        }

        int headPairs = Math.Min(layout.Heads.Count, house.MemberPortraits.Count);
        var portraits = new List<(NeighborhoodRolloverLayout.Rect Rect, OriginalGameplayOverlay.Image Image)>(headPairs);
        for (int i = 0; i < headPairs; i++)
        {
            if (house.MemberPortraits[i] is { } portrait)
                portraits.Add((layout.Heads[i], portrait));
        }

        var card = new RolloverCard(houseNumber, new CGSize(boxW, boxH), lineImages, font.LineHeight, portraits);
        _rolloverCache = card;
        return card;
    }

    public sealed class ParsedWebExport
    {
        private readonly IReadOnlyList<Manifest.Entry> _entries;
        private readonly IReadOnlyList<OriginalFamilyPickerOverlay.Family> _families;
        private readonly string _sessionRoot;

        internal ParsedWebExport(
            IReadOnlyList<Manifest.Entry> entries,
            IReadOnlyList<OriginalFamilyPickerOverlay.Family> families,
            string sessionRoot)
        {
            _entries = entries;
            _families = families;
            _sessionRoot = sessionRoot;
        }

        public IReadOnlyList<(int House, string Thumbnail, string Exterior, string Floor1, string? Floor2)> WebHouseRenderRequests =>
            BuildWebHouseRenderRequests(_entries, _sessionRoot);

        public IReadOnlyList<NeighborhoodWebExport.Family> WebFamilies(
            IReadOnlyDictionary<int, NeighborhoodWebExport.HouseViews>? houseViews = null) =>
            BuildWebFamilies(_entries, _families, _sessionRoot, houseViews);
    }

    public static ParsedWebExport ReadWebExportManifest(string manifestPath, string sessionPath)
    {
        ArgumentNullException.ThrowIfNull(manifestPath);
        ArgumentNullException.ThrowIfNull(sessionPath);

        var manifestInfo = new FileInfo(manifestPath);
        if (!manifestInfo.Exists)
            throw new FileNotFoundException("Neighborhood manifest not found", manifestPath);
        if (manifestInfo.Length > 4 * 1024 * 1024)
            throw new ContentError("Neighborhood manifest exceeds 4 MiB");

        byte[] manifestData = File.ReadAllBytes(manifestPath);
        if (manifestData.Length > 4 * 1024 * 1024)
            throw new ContentError("Neighborhood manifest exceeds 4 MiB");

        var manifest = JsonSerializer.Deserialize<Manifest>(manifestData)
            ?? throw new ContentError("Neighborhood manifest decoded to null");
        string root = LotScene.ResolveRealPath(sessionPath);
        return new ParsedWebExport(manifest.Entries, manifest.Families ?? [], root);
    }

    public IReadOnlyList<NeighborhoodWebExport.Family> WebFamilies(
        IReadOnlyDictionary<int, NeighborhoodWebExport.HouseViews>? houseViews = null) =>
        BuildWebFamilies(_entries, Families, _sessionRoot, houseViews);

    public IReadOnlyList<(int House, string Thumbnail, string Exterior, string Floor1, string? Floor2)> WebHouseRenderRequests =>
        BuildWebHouseRenderRequests(_entries, _sessionRoot);

    private static IReadOnlyList<NeighborhoodWebExport.Family> BuildWebFamilies(
        IReadOnlyList<Manifest.Entry> entries,
        IReadOnlyList<OriginalFamilyPickerOverlay.Family> families,
        string sessionRoot,
        IReadOnlyDictionary<int, NeighborhoodWebExport.HouseViews>? houseViews)
    {
        var result = new List<NeighborhoodWebExport.Family>();
        foreach (var entry in entries)
        {
            if (!entry.Occupied || !entry.Residential || string.IsNullOrEmpty(entry.FamilyName))
                continue;

            NeighborhoodWebExport.HouseViews? views = null;
            houseViews?.TryGetValue(entry.House, out views);
            result.Add(new NeighborhoodWebExport.Family(
                name: entry.FamilyName,
                lot: entry.House,
                street: entry.Street ?? 0,
                members: entry.MemberImages?.Count ?? 0,
                friends: entry.FamilyFriends ?? 0,
                cashBalance: entry.FamilyCashBalance,
                memberNames: entry.MemberNames ?? [],
                memberThumbnails: ThumbnailData(entry.MemberImages, sessionRoot),
                memberProfiles: entry.MemberProfiles ?? [],
                scrapbookPhotos: ScrapbookPhotos(entry.ScrapbookPhotos, sessionRoot),
                houseViews: views,
                houseSquareFeet: entry.HouseSquareFeet,
                houseBathrooms: entry.HouseBathrooms,
                houseBedrooms: entry.HouseBedrooms,
                houseFloors: entry.HouseFloors,
                houseValue: entry.HouseValue,
                houseSizeRating: entry.HouseSizeRating,
                houseFurnishingsRating: entry.HouseFurnishingsRating,
                houseYardRating: entry.HouseYardRating,
                houseUpkeepRating: entry.HouseUpkeepRating,
                houseLayoutRating: entry.HouseLayoutRating));
        }

        foreach (var fam in families)
        {
            result.Add(new NeighborhoodWebExport.Family(
                name: fam.Name,
                lot: 0,
                street: 0,
                members: fam.Members.Count,
                friends: fam.Friends,
                memberNames: fam.Members,
                memberProfiles: fam.MemberProfiles ?? []));
        }

        return result;
    }

    private static IReadOnlyList<(int House, string Thumbnail, string Exterior, string Floor1, string? Floor2)> BuildWebHouseRenderRequests(
        IReadOnlyList<Manifest.Entry> entries,
        string sessionRoot)
    {
        var requests = new List<(int, string, string, string, string?)>();
        foreach (var entry in entries)
        {
            if (!entry.Occupied || !entry.Residential || entry.RenderScenes is not { } scenes)
                continue;
            if (ResolveSessionFileInRoot(sessionRoot, scenes.Thumbnail) is not { } thumbnail
                || ResolveSessionFileInRoot(sessionRoot, scenes.Exterior) is not { } exterior
                || ResolveSessionFileInRoot(sessionRoot, scenes.Floor1) is not { } floor1)
            {
                continue;
            }

            string? floor2 = scenes.Floor2 is not null ? ResolveSessionFileInRoot(sessionRoot, scenes.Floor2) : null;
            requests.Add((entry.House, thumbnail, exterior, floor1, floor2));
        }
        return requests;
    }

    private IReadOnlyList<byte[]?> ThumbnailData(IReadOnlyList<string?>? paths) =>
        ThumbnailData(paths, _sessionRoot);

    private static IReadOnlyList<byte[]?> ThumbnailData(IReadOnlyList<string?>? paths, string sessionRoot)
    {
        if (paths is null || paths.Count == 0)
            return [];

        var result = new byte[]?[paths.Count];
        for (int i = 0; i < paths.Count; i++)
        {
            if (paths[i] is not { } path)
                continue;
            if (ResolveSessionFileInRoot(sessionRoot, path) is not { } file)
                continue;
            try
            {
                result[i] = File.ReadAllBytes(file);
            }
            catch
            {
                result[i] = null;
            }
        }
        return result;
    }

    private static IReadOnlyList<NeighborhoodWebExport.ScrapbookPhoto> ScrapbookPhotos(
        IReadOnlyList<Manifest.Entry.ScrapbookPhotoSource>? sources,
        string sessionRoot)
    {
        if (sources is null || sources.Count == 0)
            return [];

        var result = new NeighborhoodWebExport.ScrapbookPhoto[sources.Count];
        for (int i = 0; i < sources.Count; i++)
        {
            var source = sources[i];
            result[i] = new NeighborhoodWebExport.ScrapbookPhoto(
                WebImageData(source.Image, sessionRoot),
                source.Thumbnail is not null ? WebImageData(source.Thumbnail, sessionRoot) : null,
                source.Caption);
        }
        return result;
    }

    private static byte[]? WebImageData(string path, string sessionRoot)
    {
        if (ResolveSessionFileInRoot(sessionRoot, path) is not { } file)
            return null;
        var info = new FileInfo(file);
        if (info.Length > 32 * 1024 * 1024)
            return null;
        try
        {
            return File.ReadAllBytes(file);
        }
        catch
        {
            return null;
        }
    }

    public bool IsEnabled(BannerAction action) => action switch
    {
        BannerAction.Quit or BannerAction.Bulldoze or BannerAction.ReturnHome or BannerAction.SimsLogo or BannerAction.Mods => true,
        BannerAction.Neighborhoods => Mode == 1,
        BannerAction.ImportFamily => _importEnabled,
        BannerAction.SelectFamily => Mode == 1 || Mode == 7,
        BannerAction.Credits => Mode == 1 && !_customMap,
        BannerAction.Internet => Mode is 1 or 2 or 3 or 5,
        BannerAction.Downtown or BannerAction.Vacation or BannerAction.StudioTown or BannerAction.MagicTown =>
            _installedBannerActions.Contains(action),
        BannerAction.Rezone => true,
        _ => false
    };

    private CGRect BannerRect(BannerAction action, CGSize canvas, float uiScale = 1f)
    {
        var (left, top, factor) = Transform(canvas, uiScale);
        if (!_bannerButtons.TryGetValue(action, out var sheet))
            return CGRect.Zero;

        var position = action.Position(Mode);
        double baseY = action == BannerAction.Credits ? top : TopChromeY(top, factor);
        return new CGRect(
            left + position.X * factor,
            baseY + position.Y * factor,
            sheet.Size.Width / action.FrameCount() * factor,
            sheet.Size.Height * factor);
    }

    public BannerAction? BannerActionAt(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        if (_travelFilter is not null)
            return null;

        var (left, _, factor) = Transform(canvas, uiScale);
        BannerAction? best = null;
        double bestDx = double.PositiveInfinity;
        foreach (var action in BannerActionExtensions.AllCases)
        {
            if (!_bannerButtons.ContainsKey(action))
                continue;
            var rect = BannerRect(action, canvas, uiScale);
            if (!rect.Contains(point))
                continue;
            double cx = action == BannerAction.Credits || action == BannerAction.SimsLogo
                ? rect.MidX
                : left + (action.Position(Mode).X + action.RingCenterX1x()) * factor;
            double dx = Math.Abs(point.X - cx);
            if (dx < bestDx)
            {
                bestDx = dx;
                best = action;
            }
        }
        return best;
    }

    public void UpdateBannerHover(CGPoint point, CGSize canvas, bool quickTips, float uiScale = 1f)
    {
        _hoveredTravelFilter = TravelFilterIndex(point, canvas, uiScale);
        var hit = BannerActionAt(point, canvas, uiScale);
        HoveredBanner = hit is { } a && IsEnabled(a) ? a : null;
        _hoveredTipAction = hit;

        if (_hoveredTipAction is { } action
            && BannerTooltip(point, canvas, uiScale) is { } text
            && (_tooltipFont ?? _font) is { } font)
        {
            if (_bannerTip is not { } existing || existing.Action != action || !string.Equals(existing.Text, text, StringComparison.Ordinal))
            {
                _bannerTipStartedAt = null;
                try
                {
                    var image = OriginalGameplayOverlay.CreateImage(_device, PlacementTooltip.RasterizeHiDpi(UiText.T(text), font));
                    _bannerTip = (action, text, image);
                }
                catch
                {
                    _bannerTip = null;
                }
            }
        }
        else
        {
            _bannerTip = null;
            _bannerTipStartedAt = null;
        }

        if (_bannerTipQuickTips != quickTips)
        {
            _bannerTipStartedAt = null;
            _bannerTipQuickTips = quickTips;
        }
    }

    public string? BannerTooltip(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        if (BannerActionAt(point, canvas, uiScale) is not { } action)
            return null;
        if (!_bannerTooltips.TryGetValue(action, out string? text))
            return null;

        if (action == BannerAction.Neighborhoods && Mode == 1)
        {
            string currentName = _townNames.TryGetValue(Neighborhood, out string? n) && !string.IsNullOrWhiteSpace(n)
                ? n
                : $"Neighborhood {Neighborhood.ToString(CultureInfo.InvariantCulture)}";
            return $"{text}: {currentName}";
        }
        return text;
    }

    public IReadOnlyList<(string Label, CGRect Rect)> BannerControls(CGSize canvas, float uiScale = 1f)
    {
        bool hasDedicatedCreditsButton = _bannerButtons.ContainsKey(BannerAction.Credits) && IsEnabled(BannerAction.Credits);
        var result = new List<(string Label, CGRect Rect)>();
        foreach (var action in BannerActionExtensions.AllCases)
        {
            if (!_bannerButtons.ContainsKey(action) || !IsEnabled(action))
                continue;
            if (action == BannerAction.SimsLogo && hasDedicatedCreditsButton)
                continue;

            string label = _bannerTooltips.GetValueOrDefault(action) ?? action.FallbackTooltip();
            result.Add((label, BannerRect(action, canvas, uiScale)));
        }
        return result;
    }

    public IReadOnlyList<(string Label, CGRect Rect)> Controls(CGSize canvas, float uiScale = 1f)
    {
        var (left, top, factor) = Transform(canvas, uiScale);
        var result = new (string Label, CGRect Rect)[_houses.Length];
        for (int i = 0; i < _houses.Length; i++)
        {
            var house = _houses[i];
            var rect = new CGRect(
                left + house.HitRect.MinX * factor,
                top + house.HitRect.MinY * factor,
                house.HitRect.Width * factor,
                house.HitRect.Height * factor);
            int id = house.Entry.House;
            string label = CanCreateHousehold(id)
                ? $"Create a household on vacant lot {id}"
                : $"Open house {id}";
            result[i] = (label, rect);
        }
        return result;
    }

    public IReadOnlyList<DrawItem> DrawItems(CGSize canvas, float uiScale = 1f, double? time = null, bool suppressTooltips = false)
    {
        double now = time ?? MonotonicNowSeconds();
        var (left, top, factor) = Transform(canvas, uiScale);
        var backgroundRect = new CGRect(left, top, _canvasWidth * factor, _canvasHeight * factor);
        var items = new List<DrawItem>();

        var mapRect = _extendedBackground is { } extendedBackground
            ? new CGRect(
                left + extendedBackground.OffsetX * factor,
                top + extendedBackground.OffsetY * factor,
                extendedBackground.Width * factor,
                extendedBackground.Height * factor)
            : backgroundRect;

        bool hasSurround = mapRect.MinX > 0.5 || mapRect.MinY > 0.5 || mapRect.MaxX < canvas.Width - 0.5 || mapRect.MaxY < canvas.Height - 0.5;
        if (hasSurround)
        {
            items.Add(new DrawItem(_largeBackground ?? _outerFill, new CGRect(0, 0, canvas.Width, canvas.Height)));
        }

        items.Add(new DrawItem(_extendedBackground?.Image ?? Background, mapRect));

        void AppendAnimations(bool multiFrame)
        {
            double animElapsed = time.HasValue && time.Value < _startedAt * 0.5
                ? Math.Max(0.0, time.Value)
                : Math.Max(0.0, now - _startedAt);
            foreach (var animation in _animations)
            {
                int count = animation.Frames.Count;
                if ((count > 1) != multiFrame)
                    continue;
                int totalFrames = _pulsate ? count * 2 - 2 : count;
                int cycleFrames = Math.Max(1, totalFrames);
                double phase = animElapsed / _frameDuration;
                int frame = (int)phase % cycleFrames;
                int current = frame < count ? frame : Math.Max(0, totalFrames - frame);
                var currentImage = animation.Frames[current];
                items.Add(new DrawItem(
                    currentImage,
                    new CGRect(
                        left + animation.Position.X * factor,
                        top + animation.Position.Y * factor,
                        currentImage.Size.Width * factor,
                        currentImage.Size.Height * factor)));
            }
        }

        AppendAnimations(multiFrame: true);

        // Painter's order ensures foreground multi-story roofs (e.g. Downtown House 26) occlude rear lawns (House 27).
        DrawItem? hoveredVacationBadge = null;
        foreach (var house in _housesBackToFront)
        {
            var entry = house.Entry;
            double scale = factor / _houseScale;
            double closedW = house.Closed.Size.Width;
            double closedH = house.Closed.Size.Height;
            double x = left + entry.X * factor + (house.XOff / 2.0 - closedW / 2.0) * scale;
            double y = top + entry.Y * factor + (house.BaseYOff / 2.0 - closedH / 2.0) * scale;
            bool isHovered = HoveredHouse == entry.House || house == _movingHouse;
            if (ShowZones || MovingLots || isHovered && house.Highlight != null)
            {
                var highlight = ZoneOutline(house);
                var rect = house.HitRect;
                items.Add(new DrawItem(highlight, new CGRect(left + rect.X * factor, top + rect.Y * factor, rect.Width * factor, rect.Height * factor)));
            }
            if (house.Highlight != null && entry.LotHasHouse != true) continue;
            if ((_extendedBackground is null || entry.LotHasHouse != false) && !(isHovered && house.HasHighResThumbnail))
            {
                items.Add(new DrawItem(
                    house.Closed,
                    new CGRect(x, y, closedW * scale, closedH * scale)));
            }

            if (isHovered)
            {
                double openW = house.Open.Size.Width;
                double openH = house.Open.Size.Height;
                double openX = left + entry.X * factor + (house.XOff / 2.0 - openW / 2.0) * scale;
                double openY = y - house.AddYOff * scale;
                var openRect = new CGRect(openX, openY, openW * scale, openH * scale);
                items.Add(new DrawItem(house.Open, openRect));

                if (entry.OnVacation == true && _vacationMark is { } mark)
                {
                    double markW = mark.Size.Width * scale;
                    double markH = mark.Size.Height * scale;
                    hoveredVacationBadge = new DrawItem(
                        mark,
                        new CGRect(openRect.MidX - markW / 2.0, openRect.MidY - markH / 2.0, markW, markH));
                }
            }
        }

        if (hoveredVacationBadge is { } vacationBadge)
            items.Add(vacationBadge);

        AppendAnimations(multiFrame: false);

        if (Mode is 1 or 4 && !_nessie.Active && _nessieFrames.Count == 3)
        {
            double wholeSecond = Math.Floor(now);
            if (wholeSecond > _nessie.LastRollSecond)
            {
                _nessie.LastRollSecond = wholeSecond;
                if (Random.Shared.Next(1000) == 1)
                    TriggerNessie(now);
            }
        }

        if (_nessie.Active && _nessieFrames.Count == 3)
        {
            double elapsed = Math.Max(0.0, now - _nessie.StartedAt);
            double tick = elapsed * 10.0;
            float swimTicks = Math.Max(1f, (_nessie.StartX - _nessie.StopX) / 2f);
            OriginalGameplayOverlay.Image? nessImg = null;
            float nx = _nessie.StartX;
            float ny = _nessie.StartY;
            if (tick < 1.0)
            {
                nessImg = _nessieFrames[0];
            }
            else if (tick < 2.0)
            {
                nessImg = _nessieFrames[1];
            }
            else if (tick < 2.0 + swimTicks)
            {
                float s = (float)(tick - 2.0);
                nx = _nessie.StartX - 2f * s;
                ny = _nessie.StartY + s;
                nessImg = _nessieFrames[2];
            }
            else if (tick < 3.0 + swimTicks)
            {
                nx = _nessie.StopX;
                ny = _nessie.StartY + swimTicks;
                nessImg = _nessieFrames[1];
            }
            else if (tick < 4.0 + swimTicks)
            {
                nx = _nessie.StopX;
                ny = _nessie.StartY + swimTicks;
                nessImg = _nessieFrames[0];
            }
            else
            {
                _nessie.Active = false;
            }

            if (nessImg is { } validNess)
            {
                items.Add(new DrawItem(
                    validNess,
                    new CGRect(left + nx * factor, top + ny * factor, validNess.Size.Width * factor, validNess.Size.Height * factor)));
            }
        }

        if (Mode == 5 && _carsActive && _carFrames.Count > 0)
        {
            double dt = Math.Max(0.0, now - _carsStartedAt) * _carsSpeed;
            foreach (var car in _cars)
            {
                float cx = ((car.X + (float)(car.Dx * dt)) % 920f + 920f) % 920f - 60f;
                float cy = ((car.Y + (float)(car.Dy * dt)) % 680f + 680f) % 680f - 40f;
                var carImg = _carFrames[car.SpriteIndex % _carFrames.Count];
                items.Add(new DrawItem(
                    carImg,
                    new CGRect(left + cx * factor, top + cy * factor, carImg.Size.Width * factor, carImg.Size.Height * factor)));
            }
        }

        if (Mode == 7 && _balloonFrames.Count == 16)
        {
            double angle = Math.Max(0.0, now - _startedAt) * 0.15;
            double bx = 400.0 + 250.0 * Math.Cos(angle);
            double by = 260.0 + 110.0 * Math.Sin(angle);
            int dirFrame = ((int)Math.Floor((angle % (2.0 * Math.PI)) / (2.0 * Math.PI) * 16.0)) % 16;
            var balloonImg = _balloonFrames[dirFrame];
            items.Add(new DrawItem(
                balloonImg,
                new CGRect(left + (bx - balloonImg.Size.Width / 2.0) * factor, top + (by - balloonImg.Size.Height / 2.0) * factor,
                    balloonImg.Size.Width * factor, balloonImg.Size.Height * factor)));
        }

        if (_travelFilter is { } activeFilter && _filterMarkers.TryGetValue(activeFilter.SelectedMask, out var marker))
        {
            ReadOnlySpan<int> pulseFrames = [0, 1, 2, 2, 1, 0];
            int frame = pulseFrames[(int)(Math.Max(0.0, now - _startedAt) * (2.0 * Math.PI)) % 6];
            foreach (var house in _houses)
            {
                var entry = house.Entry;
                if (!activeFilter.Marks(IsCommunityLot(entry), entry.FilterFlags ?? 0, IsVisitableHome(entry)))
                    continue;
                double yOffset = entry.House == 23 ? 10 : 70;
                items.Add(new DrawItem(
                    marker,
                    new CGRect(
                        left + (entry.X - 24) * factor,
                        top + (entry.Y - yOffset) * factor,
                        marker.Size.Width * factor / 3.0,
                        marker.Size.Height * factor),
                    uv: new Vector4(frame / 3f, 0f, 1f / 3f, 1f)));
            }
        }

        if (hasSurround)
        {
            AppendSurroundMask(canvas, mapRect, factor, items);
        }

        double chromeTop = TopChromeY(top, factor);
        if (_travelFilter is null && _banner is { } banner)
        {
            items.Add(new DrawItem(
                banner,
                new CGRect(
                    backgroundRect.MinX,
                    chromeTop,
                    banner.Size.Width * factor,
                    banner.Size.Height * factor)));
        }

        if (_travelFilter is null)
        {
            foreach (var action in BannerActionExtensions.AllCases)
            {
                if (!_bannerButtons.TryGetValue(action, out var sheet))
                    continue;
                float frame = !IsEnabled(action) ? 3f
                    : ((action == BannerAction.Bulldoze && EvictMode) || (action == BannerAction.Rezone && RezoneMode)) ? 2f
                    : HoveredBanner == action ? 1f : 0f;
                float frames = action.FrameCount();
                items.Add(new DrawItem(
                    sheet,
                    BannerRect(action, canvas, uiScale),
                    uv: new Vector4(MathF.Min(frame, frames - 1f) / frames, 0f, 1f / frames, 1f)));
            }
        }

        if (_travelFilter is null && _neighborhoodNumberImage is { } numberImage)
        {
            double w = numberImage.Size.Width * factor;
            double h = numberImage.Size.Height * factor;
            double x = left + 136.5 * factor - w / 2.0;
            double y = chromeTop + 20.70 * factor - h / 2.0;
            items.Add(new DrawItem(numberImage, new CGRect(x, y, w, h)));
        }

        if (_travelFilter is { } toolbarFilter && _filterToolbar is { } toolbar)
        {
            items.Add(new DrawItem(
                toolbar,
                new CGRect(left, chromeTop, toolbar.Size.Width * factor, toolbar.Size.Height * factor)));

            var masks = toolbarFilter.Masks;
            var positions = toolbarFilter.Positions;
            for (int index = 0; index < masks.Count && index < _filterButtons.Count && index < positions.Count; index++)
            {
                var sheet = _filterButtons[index];
                float frame = !toolbarFilter.IsEnabled(index) ? 3f
                    : toolbarFilter.SelectedMask == masks[index] ? 2f
                    : _hoveredTravelFilter == index ? 1f : 0f;
                items.Add(new DrawItem(
                    sheet,
                    new CGRect(
                        left + positions[index] * factor,
                        chromeTop + 20 * factor,
                        sheet.Size.Width * factor / 4.0,
                        sheet.Size.Height * factor),
                    uv: new Vector4(frame / 4f, 0f, 0.25f, 1f)));
            }
        }

        if (!suppressTooltips)
        {
            AppendRolloverItems(left, top, factor, items);
            AppendBannerTipItems(canvas, uiScale, items);
        }
        return items;
    }

    private void AppendSurroundMask(CGSize canvas, CGRect mapRect, double factor, List<DrawItem> items)
    {
        _ = factor;
        ReadOnlySpan<CGRect> margins =
        [
            new(0, 0, Math.Max(0, mapRect.MinX), canvas.Height),
            new(mapRect.MaxX, 0, Math.Max(0, canvas.Width - mapRect.MaxX), canvas.Height),
            new(mapRect.MinX, 0, mapRect.Width, Math.Max(0, mapRect.MinY)),
            new(mapRect.MinX, mapRect.MaxY, mapRect.Width, Math.Max(0, canvas.Height - mapRect.MaxY)),
        ];

        var fill = _largeBackground ?? _outerFill;
        double ch = Math.Max(1.0, canvas.Height);
        foreach (var mask in margins)
        {
            if (mask.Width <= 0.5 || mask.Height <= 0.5)
                continue;

            items.Add(new DrawItem(
                fill,
                mask,
                uv: new Vector4(0f, (float)(mask.MinY / ch), 1f, (float)(mask.Height / ch))));
        }
    }

    public static IReadOnlyList<DrawItem> NineSlice(
        OriginalGameplayOverlay.Image image,
        CGRect rect,
        double requestedEdge,
        double sourceEdge,
        float opacity = 1f) =>
        NineSlice(image, rect, edge: requestedEdge, sourceEdge: sourceEdge, opacity: opacity, outList: null);

    private static IReadOnlyList<DrawItem> NineSlice(
        OriginalGameplayOverlay.Image image,
        CGRect rect,
        double edge,
        double sourceEdge,
        float opacity,
        List<DrawItem>? outList)
    {
        double minX = opacity < 1f ? Math.Round(rect.MinX, MidpointRounding.AwayFromZero) : rect.MinX;
        double maxX = opacity < 1f ? Math.Round(rect.MaxX, MidpointRounding.AwayFromZero) : rect.MaxX;
        double minY = opacity < 1f ? Math.Round(rect.MinY, MidpointRounding.AwayFromZero) : rect.MinY;
        double maxY = opacity < 1f ? Math.Round(rect.MaxY, MidpointRounding.AwayFromZero) : rect.MaxY;
        double width = Math.Max(0.0, maxX - minX);
        double height = Math.Max(0.0, maxY - minY);
        double clampedEdge = Math.Min(edge, Math.Min(width / 2.0, height / 2.0));
        if (opacity < 1f)
            clampedEdge = Math.Min(Math.Round(clampedEdge, MidpointRounding.AwayFromZero), Math.Floor(Math.Min(width, height) / 2.0));
        float u = (float)Math.Min(1.0 / 3.0, sourceEdge / Math.Max(1.0, image.Size.Width));
        float v = (float)Math.Min(1.0 / 3.0, sourceEdge / Math.Max(1.0, image.Size.Height));
        double[] xs = [minX, minX + clampedEdge, maxX - clampedEdge, maxX];
        double[] ys = [minY, minY + clampedEdge, maxY - clampedEdge, maxY];
        float[] us = [0f, u, 1f - u, 1f];
        float[] vs = [0f, v, 1f - v, 1f];
        var items = outList ?? [];
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                double w = xs[column + 1] - xs[column];
                double h = ys[row + 1] - ys[row];
                if (w <= 0 || h <= 0)
                    continue;

                items.Add(new DrawItem(
                    image,
                    new CGRect(xs[column], ys[row], w, h),
                    opacity: opacity,
                    uv: new Vector4(us[column], vs[row], us[column + 1] - us[column], vs[row + 1] - vs[row])));
            }
        }
        return items;
    }

    private void AppendBannerTipItems(CGSize canvas, float uiScale, List<DrawItem> outItems)
    {
        if (_bannerTip is not { } tip
            || _hoveredTipAction != tip.Action
            || PlacementTooltip.Progress(ref _bannerTipStartedAt, _bannerTipQuickTips) is not { } progress)
        {
            return;
        }

        var (left, top, factor) = Transform(canvas, uiScale);
        double tipScale = uiScale > 0f ? Math.Min(factor, Math.Max(0.25, uiScale)) : factor;
        bool fullBleed = _extendedBackground is { } extBg && (extBg.Width > _canvasWidth || extBg.Height > _canvasHeight);
        double boundLeft = fullBleed ? 0.0 : left;
        double boundTop = fullBleed ? 0.0 : top;
        double panelRight = fullBleed ? canvas.Width : left + _canvasWidth * factor;
        double panelBottom = fullBleed ? canvas.Height : top + _canvasHeight * factor;
        var button = BannerRect(tip.Action, canvas, uiScale);
        double width = tip.Image.Size.Width * tipScale;
        double height = tip.Image.Size.Height * tipScale;
        double minX = boundLeft + 4 * factor;
        double maxX = Math.Max(minX, panelRight - width - 4 * factor);
        double x = Math.Min(Math.Max(minX, button.MidX - width / 2.0), maxX);
        double y = button.MaxY + 4 * factor;
        if (y + height > panelBottom - 4 * factor)
            y = Math.Max(boundTop + 4 * factor, button.MinY - height - 4 * factor);

        var rect = new CGRect(x, y, width, height);
        if (progress >= 1.0)
        {
            outItems.Add(new DrawItem(tip.Image, rect, opacity: 1f));
            return;
        }

        double lift = (1.0 - progress) * 2.0 * tipScale;
        outItems.Add(new DrawItem(
            tip.Image,
            new CGRect(rect.MinX, rect.MinY + lift, rect.Width, rect.Height),
            opacity: (float)Math.Clamp(progress, 0.0, 1.0)));
    }

    private void AppendRolloverItems(double left, double top, double factor, List<DrawItem> outItems)
    {
        if (HoveredHouse is not int hoveredHouse || _rolloverBackground is not { } background)
            return;

        House? house = null;
        foreach (var candidate in _houses)
        {
            if (candidate.Entry.House == hoveredHouse)
            {
                house = candidate;
                break;
            }
        }
        if (house is null || RolloverCardForHouse(hoveredHouse) is not { } card)
            return;

        var box = card.BoxSize;
        var hit = house.HitRect;
        double originX = Math.Truncate((hit.MinX + hit.MaxX) / 2.0);
        double originY = hit.MinY - box.Height - 1;
        if (originY < 3)
            originY = hit.MaxY + 2;
        if (originX < 0)
            originX = 0;
        else if (originX + box.Width >= _canvasWidth)
            originX = _canvasWidth - box.Width - 1;

        if (originY < 0)
            originY = 0;
        else if (originY + box.Height >= _canvasHeight)
            originY = _canvasHeight - box.Height - 1;

        double x = left + originX * factor;
        double y = top + originY * factor;
        outItems.AddRange(NineSlice(
            background,
            new CGRect(x, y, box.Width * factor, box.Height * factor),
            requestedEdge: 23 * factor,
            sourceEdge: 23,
            opacity: _rolloverBackgroundOpacity));

        const int inset = NeighborhoodRolloverLayout.Inset;
        for (int lineIndex = 0; lineIndex < card.Lines.Count; lineIndex++)
        {
            if (card.Lines[lineIndex] is not { } lineImg)
                continue;
            outItems.Add(new DrawItem(
                lineImg,
                new CGRect(
                    left + (originX + inset) * factor,
                    top + (originY + inset + lineIndex * card.LineHeight) * factor,
                    lineImg.Size.Width * factor,
                    lineImg.Size.Height * factor),
                opacity: 1f));
        }

        foreach (var (headRect, portraitImg) in card.Portraits)
        {
            double drawW = Math.Min(headRect.Width, portraitImg.Size.Width) * factor;
            double drawH = Math.Min(headRect.Height, portraitImg.Size.Height) * factor;
            outItems.Add(new DrawItem(
                portraitImg,
                new CGRect(
                    left + (originX + headRect.X) * factor,
                    top + (originY + headRect.Y) * factor,
                    drawW,
                    drawH),
                opacity: 1f));
        }
    }

    private static float ReadRolloverInteriorAlpha(GameContent content)
    {
        try
        {
            var alphaBmp = new SimsBitmap(content.Read("UIGraphics/Nbhd/HotSpotPopupBkgAlpha.bmp"));
            if (alphaBmp.Width > 0 && alphaBmp.Height > 0)
            {
                int centerOffset = ((alphaBmp.Height / 2) * alphaBmp.Width + (alphaBmp.Width / 2)) * 4;
                return alphaBmp.Rgba[centerOffset] / 255f;
            }
        }
        catch
        {
        }
        return 176f / 255f;
    }

    private static float GammaCoverageToLinear(float gammaAlpha)
    {
        float clamped = Math.Clamp(gammaAlpha, 0f, 1f);
        if (clamped <= 0f || clamped >= 1f)
            return clamped;
        return 1f - MathF.Pow(1f - clamped, 1.8f);
    }

    private static double MonotonicNowSeconds() =>
        Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
}
