using System.Numerics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using SimsSDL.Client;
using SimsSDL.UI;

namespace SimsSDL;

public sealed partial class LotRenderer : IDisposable
{
    public static readonly float OriginalUIBlue = (float)Math.Pow((82.0 / 255.0 + 0.055) / 1.055, 2.4);

    private const int MaxLamps = 64;

    private const int MaxCachedDynamicTextures = 256;

    private readonly record struct OrderedDrawEntry(
        int Level,
        int Layer,
        float Depth,
        bool IsMesh,
        int Index,
        SceneDrawItem Item)
    {
        public static int Compare(in OrderedDrawEntry a, in OrderedDrawEntry b, int spriteCount)
        {
            int cmp = LotScene.Elevation(a.Level).CompareTo(LotScene.Elevation(b.Level));
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = a.Layer.CompareTo(b.Layer);
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = a.Depth.CompareTo(b.Depth);
            if (cmp != 0)
            {
                return cmp;
            }

            int lhsOrdinal = a.IsMesh ? spriteCount + a.Index : a.Index;
            int rhsOrdinal = b.IsMesh ? spriteCount + b.Index : b.Index;
            return lhsOrdinal.CompareTo(rhsOrdinal);
        }
    }

    private readonly struct OrderedDrawEntryComparer(int spriteCount) : IComparer<OrderedDrawEntry>
    {
        public int Compare(OrderedDrawEntry x, OrderedDrawEntry y) => OrderedDrawEntry.Compare(in x, in y, spriteCount);
    }

    private readonly record struct MeshSlice(GPUBuffer Buffer, uint FirstVertex, uint VertexCount);

    private sealed class PreparedScene
    {
        public required LotScene Scene { get; init; }
        public required PickerAlphaMask[] Masks { get; init; }
        public required Dictionary<int, (int Width, int Height, bool Depth8, byte[] Pixels)> PreparedUploads { get; init; }
        public required Dictionary<int, GPUContext.SharedTextureKey> UploadKeys { get; init; }
        public required bool DeferredMasks { get; init; }
        public required List<SceneDrawItem> DrawItems { get; init; }
        public required Vector4[] AllMeshBounds { get; init; }
        public required Vector4[] StaticMeshBounds { get; init; }
        public GroundTilePicker? GroundPicker { get; init; }
        public (int Margin, SimsSDL.Core.LotSurroundings Value)? Surroundings { get; set; }
    }

    private sealed class PreviewMeshes
    {
        public required List<GPUTexture> Textures { get; init; }
        public required List<GPUBuffer?> Buffers { get; init; }
        public required List<int> VertexCounts { get; init; }
        public required CGRect Bounds { get; init; }
        public float PreviewScale { get; init; }
        public float MaxTurntableSpan { get; init; }
    }

    private sealed record CachedObjectHit(
        Vector2 Point,
        Vector2 Canvas,
        LotZoom Zoom,
        float VisualZoomFactor,
        Vector2 Pan,
        long Revision,
        long Sequence,
        int? Result);

    private sealed record CachedWallHit(
        Vector2 Point,
        Vector2 Canvas,
        LotZoom Zoom,
        float VisualZoomFactor,
        Vector2 Pan,
        long Revision,
        long Sequence,
        LotScene.WallSide? Result);

    private struct PendingMeshBatch
    {
        public GPUContext.Program Program;
        public GPUContext.DepthMode Depth;
        public GPUTexture Texture;
        public nint Sampler;
        public GPUBuffer Buffer;
        public Vector4 Tint;
        public float UVRectX;
        public Vector3 SunDir;
        public uint FirstVertex;
        public uint VertexCount;
    }

    internal static Vector3 ResolveRoofSunDirection(bool ambientActive, Vector3 ambientSun, float nightFactor = 0f)
    {
        if (ambientActive)
        {
            var horiz = new Vector2(ambientSun.Y, ambientSun.Z);
            float hLen = horiz.Length();
            if (hLen > 0.05f)
            {
                const float invSqrt2 = 0.70710678f;
                float up = Math.Clamp(ambientSun.X, 0.25f, 0.78f);
                float targetHoriz = MathF.Sqrt(MathF.Max(0f, 1f - up * up));
                horiz *= targetHoriz / hLen;
                var sunDir = Vector3.Normalize(new Vector3(
                    (horiz.X + horiz.Y) * invSqrt2,
                    up,
                    (horiz.X - horiz.Y) * invSqrt2));
                if (nightFactor > 0.01f)
                {
                    return Vector3.Normalize(Vector3.Lerp(sunDir, Vector3.UnitY, Math.Clamp(nightFactor, 0f, 1f) * 0.78f));
                }

                return sunDir;
            }
        }

        return Vector3.Normalize(new Vector3(0.75f, 0.55f, -0.35f));
    }

    private enum SpritePassMode
    {
        Single,
        OpaqueCore,
        EdgeFringe,
    }

    public GPUContext GPU { get; }
    public LotScene? Scene { get; private set; }
    private List<PickerAlphaMask> _sceneMasks = [];
    private List<LotScene.Texture> _deferredPixelTextures = [];
    public string? SceneRoot { get; private set; }
    private long _sceneRevision;
    private long _animationSequence;
    private List<GPUTexture> _sceneTextures = [];
    public int BaseTextureCount { get; private set; }
    private Dictionary<string, int> _textureIndexByFile = new();
    private Dictionary<string, GPUTexture> _cachedTextures = new();
    private Dictionary<string, PickerAlphaMask> _cachedMasks = new();
    private const long MaxLotTextureLruBytes = 128L * 1024 * 1024;
    private readonly Dictionary<string, (GPUTexture Texture, PickerAlphaMask? Mask, long EstimatedBytes)> _lotTextureLru = new();
    private readonly LinkedList<string> _lotTextureLruOrder = new();
    private readonly Dictionary<string, LinkedListNode<string>> _lotTextureLruNodes = new();
    private long _lotTextureLruBytes;
    private readonly Dictionary<string, GPUTexture> _dynamicTextureCache = new();
    private readonly Dictionary<string, PickerAlphaMask> _dynamicMaskCache = new();
    private readonly List<string> _dynamicTextureOrder = [];
    private GPUBuffer? _terrainBuffer;
    private GPUBuffer? _surroundingsTerrain;
    private GPUBuffer? _surroundingsRoadBuffer;
    private List<(LotScene.Mesh Mesh, MeshSlice Slice)> _surroundingsRoads = [];
    private GPUTexture? _surroundingsSurfaceMask;
    private IReadOnlyList<LotScene.Sprite> _surroundingsDecorations = [];
    private IReadOnlyList<SimsNative.Plugins.PluginSceneryInstance> _surroundingsScenery = [];
    private int _surroundingsMargin;
    private (int Margin, SimsSDL.Core.LotSurroundings Value)? _preparedSurroundings;
    private static readonly IReadOnlySet<(int X, int Y)> s_noHiddenFloors = new HashSet<(int X, int Y)>();
    private IReadOnlySet<(int X, int Y)> _hiddenLotFloors = s_noHiddenFloors;
    private Vector2? _lastAmbientCanvas;
    private long _surroundingsGeneration;
    private List<MeshSlice?> _meshSlices = [];
    private readonly GPUBuffer?[] _dynamicMeshRing = new GPUBuffer?[3];
    private int _dynamicMeshRingSlot;
    private readonly GPUBuffer?[] _overlayBatchRing = new GPUBuffer?[4];
    private int _overlayBatchRingSlot;
    private readonly List<SpriteBatchVertex> _overlayBatchScratch = [];
    private readonly List<(int Phase, nint Texture, uint FirstInstance, uint InstanceCount)> _overlayRunsScratch = [];
    private readonly GPUBuffer?[] _depthStampBatchRing = new GPUBuffer?[4];
    private int _depthStampRingSlot;
    private readonly List<(nint T0, nint T1, SpriteBatchVertex Vertex)> _depthStampEntriesScratch = [];
    private readonly List<SpriteBatchVertex> _depthStampVerticesScratch = [];
    private readonly GPUBuffer?[] _depthColorBatchRing = new GPUBuffer?[4];
    private int _depthColorRingSlot;
    private readonly List<SpriteBatchVertex> _depthColorVerticesScratch = [];
    private readonly List<(nint T0, nint T1, uint FirstInstance, uint InstanceCount)> _depthColorRunsScratch = [];
    private bool _depthSpriteColorIsBlank;
    private AvatarVertex[] _dynamicVertexScratch = [];
    private List<ulong> _dynamicMeshHashes = [];
    private List<ulong> _dynamicMeshHashesScratch = [];
    private readonly record struct RenderedDynSprite(int ObjectId, nint ColorTex, nint DepthTex, float X, float Y, float W, float H, bool Flip, int Level, int Layer, float Depth, float Slope = 0f);
    private readonly record struct RenderedDynMesh(int ObjectId, ulong VertHash, Vector4 Bounds);
    private long _lastPluginSceneRevision = -1;
    private long _lastPluginAnimSeq = -1;
    private long _lastPluginDynSpriteSeq = -1;
    private long _foliageSequence;
    private int _lastPlantCount;
    private long RenderedSpriteSequence => _worldShadowSpriteSeq + _foliageSequence;
    private LotZoom _lastPluginAssetZoom;
    private byte[]? _lastPluginVoxelPixels;
    private List<RenderedDynMesh> _lastPluginDynMeshes = [];
    private List<RenderedDynMesh> _currPluginDynMeshes = [];
    private List<RenderedDynSprite> _lastPluginDynSprites = [];
    private List<RenderedDynSprite> _currPluginDynSprites = [];
    private readonly HashSet<RenderedDynSprite> _dynSpriteDiffSet = [];
    private readonly List<Vector4> _dirtySceneBoxesScratch = [];
    private Vector4[] _meshBounds = [];
    private List<LotScene.Sprite> _staticSprites = [];
    private List<LotScene.Mesh> _staticMeshes = [];
    private int _staticSpriteCount;
    private int _staticMeshCount;
    private List<MeshSlice?> _staticMeshSlices = [];
    private (MeshSlice Slice, int Texture)? _floorDepth;
    private Vector4[] _staticMeshBounds = [];
    private readonly Vector4[][] _animationMeshBounds = [[], []];
    private List<OrderedDrawEntry> _staticDrawEntries = [];
    private int[] _staticShadowSpriteIndices = [];
    private List<int> _activeShadowSpriteIndices = [];
    private List<int> _activeShadowSpriteIndicesScratch = [];
    private int[] _staticDynamicShadowSpriteIndices = [];
    private List<int> _dynamicShadowSpriteIndices = [];
    private List<int> _dynamicShadowSpriteIndicesScratch = [];
    private List<SceneDrawItem> _drawItems = [];
    private List<SceneDrawItem> _drawItemsScratch = [];
    private readonly List<SceneDrawItem> _buriedItems = [];
    private GPUBuffer? _depthResetBuffer;
    private GPUTexture? _depthResetTexture;

    private (GPUBuffer Buffer, GPUTexture Texture)? DepthResetQuad()
    {
        if (_depthResetBuffer is null)
        {
            ReadOnlySpan<Vector2> corners = [new(0f, 0f), new(1f, 0f), new(0f, 1f), new(0f, 1f), new(1f, 0f), new(1f, 1f)];
            var vertices = new AvatarVertex[corners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                vertices[i] = new AvatarVertex { Position = new Vector4(corners[i].X, corners[i].Y, 1f, 1f) };
            }

            _depthResetBuffer = GPU.MakeStorageBuffer(vertices);
        }

        if (_depthResetTexture is null)
        {
            var uploaded = GPU.UploadTextures([(1, 1, false, new byte[] { 255, 255, 255, 255 })]);
            _depthResetTexture = uploaded.Count > 0 ? uploaded[0] : null;
        }

        return _depthResetBuffer is { } buffer && _depthResetTexture is { } texture ? (buffer, texture) : null;
    }

    private void SplitBuriedItems(LotScene scene)
    {
        _buriedItems.Clear();
        int count = 0;
        while (count < _drawItems.Count)
        {
            SceneDrawItem item = _drawItems[count];
            int level = item.IsSprite
                ? (uint)item.Index < (uint)scene.Sprites.Count ? scene.Sprites[item.Index].Level ?? 1 : 1
                : scene.Meshes is { } meshes && (uint)item.Index < (uint)meshes.Count ? meshes[item.Index].Level ?? 1 : 1;
            if (!scene.Buried(level))
            {
                break;
            }

            count += 1;
        }

        if (count > 0)
        {
            _buriedItems.AddRange(_drawItems.GetRange(0, count));
            _drawItems.RemoveRange(0, count);
        }
    }
    private readonly List<LotScene.Mesh> _dynamicMeshesScratch = [];
    private readonly List<OrderedDrawEntry> _dynamicEntriesScratch = [];
    private readonly List<MeshSlice?> _dynamicSlicesScratch = [];

    private static bool HasFloorShadow(LotScene.Sprite sprite) =>
        sprite.Wall is null && (sprite.FloorShadow is not null || sprite.FloorShadowNear is not null || sprite.FloorShadowFar is not null);
    private ScenePicker? _picker;
    private bool _pickerDirty;
    private CachedObjectHit? _cachedObjectHit;
    private CachedWallHit? _cachedWallHit;
    private GroundTilePicker? _groundPicker;

    private TerrainVertex[] _placementVertices = [];
    private GPUBuffer? _placementBuffer;
    private TerrainVertex[] _upperPlacementVertices = [];
    private GPUBuffer? _upperPlacementBuffer;
    private bool _placementDirty;
    private BuildableArea? _buildableLevel1;
    private BuildableArea? _buildableLevel2;
    private GPUBuffer? _buildGridLevel1Buffer;
    private GPUBuffer? _buildGridLevel2Buffer;
    private GPUBuffer? _buildGridFoundationBuffer;
    private bool _buildGridDirty;
    private AvatarVertex[] _floorBrushVertices = [];
    private GPUBuffer? _floorBrushBuffer;
    private bool _floorBrushDirty;
    private string? _floorBrushTextureKey;
    private (int Width, int Height, bool Depth8, byte[] Pixels)? _floorBrushPixels;
    private GPUTexture? _floorBrushTexture;
    private PlacementPreview.GhostData? _placementGhost;
    public bool? PlacementIsValid { get; private set; }
    private (int Width, int Height, bool Depth8, byte[] Pixels)[]? _ghostPixels;
    private IReadOnlyList<GPUTexture> _ghostTextures = [];
    private string[] _ghostTextureKeys = [];

    public PlacementPreview.GhostData? BuildCursor { get; private set; }
    private (int Width, int Height, bool Depth8, byte[] Pixels)[]? _buildCursorPixels;
    private IReadOnlyList<GPUTexture> _buildCursorTextures = [];
    private string[] _buildCursorTextureKeys = [];
    public PlacementPreview.GhostData? WallPaintPreview { get; private set; }
    private (int Width, int Height, bool Depth8, byte[] Pixels)[]? _wallPaintPixels;
    private IReadOnlyList<GPUTexture> _wallPaintTextures = [];
    private string[] _wallPaintTextureKeys = [];
    private readonly Dictionary<LotScene.WallSide, LotScene.Sprite> _wallPaintByWall = new();

    public bool ShowsPlacement { get; set; }
    public bool ShowsGhost { get; set; }
    public bool ShowsBuildCursor { get; set; }

    public Vector2? BuildCursorTip { get; set; }
    public bool LiveMode { get; set; }
    public bool SuppressControlPanelInset { get; set; }

    public int Speed { get; set; }
    public bool AmbientPaused { get; set; }
    public float UIScale { get; set; } = 2f;

    private LotZoom _zoom = LotZoom.Near;
    private float _visualZoomFactor = LotZoom.Near.Factor();

    private float TargetZoomFactor => _zoom.Factor();

    public LotZoom Zoom
    {
        get => _zoom;
        set
        {
            _zoom = value;
            _visualZoomFactor = value.Factor();
        }
    }

    public float VisualZoomFactor => _visualZoomFactor;
    public bool IsZoomInterpolating => MathF.Abs(_visualZoomFactor - TargetZoomFactor) > 1e-4f;

    private const float FarToMediumZoomMidpoint = 0.70710678f;
    private const float MediumToNearZoomMidpoint = 1.41421356f;

    public LotZoom EffectiveVisualZoom => !DrawsLot
        ? Zoom.AssetZoom()
        : _visualZoomFactor < FarToMediumZoomMidpoint
            ? LotZoom.Far
            : _visualZoomFactor < MediumToNearZoomMidpoint
                ? LotZoom.Medium
                : LotZoom.Near;

    internal LotZoom AssetZoomForScale(float scale, LotZoom fallback) => !DrawsLot
        ? fallback.AssetZoom()
        : AntiAliasedSprites
            ? (scale >= 0.55f ? LotZoom.Near : LotZoom.Medium)
            : (scale >= MediumToNearZoomMidpoint
                ? LotZoom.Near
                : scale >= FarToMediumZoomMidpoint
                    ? LotZoom.Medium
                    : LotZoom.Far);

    public void SnapVisualZoom(LotZoom zoom) => Zoom = zoom;

    internal (LotZoom Zoom, float VisualFactor) SaveVisualZoom() => (_zoom, _visualZoomFactor);

    internal void RestoreVisualZoom((LotZoom Zoom, float VisualFactor) saved)
    {
        _zoom = saved.Zoom;
        _visualZoomFactor = saved.VisualFactor;
    }

    public int TerrainDetail { get; set; } = 2;

    public int CharacterDetail { get; set; } = 2;

    public int PanAssignments { get; private set; }

    private Vector2 _pan = Vector2.Zero;
    public Vector2 Pan
    {
        get => _pan;
        set
        {
            PanAssignments = unchecked(PanAssignments + 1);
            _pan = Scene is not null
                ? SimsSDL.Core.SceneViewport.ClampedPan(value, Scene, MathF.Max(UIScale, 0.01f) * _visualZoomFactor)
                : value;
        }
    }

    // Options > Graphics > Free Camera: the camera may go round the whole town.
    public bool FreeCamera
    {
        get => SimsSDL.Core.SceneViewport.FreeCamera;
        set => SimsSDL.Core.SceneViewport.FreeCamera = value;
    }

    // Options > Graphics > View Distance: how much of the town is built round the lot. 0 (low): only what the
    // screen shows next to the lot, the rest stays grey as in the original game; 1 (medium): half the town;
    // 2 (high): the whole town.
    public int ViewDistance { get; set; } = 1;

    public bool LightingEnabled { get; set; } = true;
    public bool AntiAliasedSprites { get; set; } = true;
    public bool SmoothSpriteEdges { get; set; } = true;

    // Keep in sync with spriteQualityBits() in sprite.frag and spriteDepth.frag.
    private const float SmoothEdgesModeBit = 0.25f;

    // Break exact texel ties consistently across mirrored, independently projected tiles.
    private static readonly Vector4 PointSampleOffset = new(1f / 256, 1f / 256, 0f, 0f);

    private float SpriteCoreModeFlag => AntiAliasedSprites ? 1f + SpriteQualityBits : 0f;
    private float SpriteFringeModeFlag => AntiAliasedSprites ? 2f + SpriteQualityBits : -1f;
    private float SpriteQualityBits => SmoothSpriteEdges ? SmoothEdgesModeBit : 0f;

    public List<UIDraw> Overlay { get; set; } = [];

    public bool DrawsLot { get; set; } = true;

    public (int Index, Dictionary<int, Vector4> Rects)? PreviewPlacement { get; set; }

    private const float PreviewTurntableAmplitudeRadians = MathF.PI * 0.25f;
    private const float PreviewTurntablePeriodSeconds = 10f;
    private bool _previewTurntableActive;
    private float _previewTurntableSeconds;

    public float PreviewTurntableYaw => _previewTurntableActive
        ? PreviewTurntableAmplitudeRadians * MathF.Sin(MathF.Tau * _previewTurntableSeconds / PreviewTurntablePeriodSeconds)
        : 0f;

    public void AdvancePreviewTurntable(float dtSeconds, bool active)
    {
        if (!active)
        {
            _previewTurntableActive = false;
            _previewTurntableSeconds = 0f;
            return;
        }

        if (!_previewTurntableActive)
        {
            _previewTurntableActive = true;
            _previewTurntableSeconds = 0f;
            return;
        }

        if (float.IsFinite(dtSeconds) && dtSeconds > 0f)
        {
            _previewTurntableSeconds = (_previewTurntableSeconds + dtSeconds) % PreviewTurntablePeriodSeconds;
        }
    }

    private readonly Dictionary<int, PreviewMeshes> _previews = new();
    private readonly Dictionary<UITexture, (int Version, GPUTexture Texture, long LastUsed)> _uiTextures =
        new(ReferenceEqualityComparer.Instance);
    private readonly List<UITexture> _uiUploadsScratch = [];
    private readonly HashSet<UITexture> _uiUploadSeenScratch = new(ReferenceEqualityComparer.Instance);
    private readonly List<(long LastUsed, UITexture Key)> _uiIdleScratch = [];
    private long _uiOverlayFrame;
    private const int UiTextureGraceFrames = 90;
    private const int MaxIdleUiTextures = 96;

    private int _sceneLoadsInFlight;
    private long _newestRequestedRevision;
    internal long NewestRequestedRevision => _newestRequestedRevision;
    private long _sceneLoadEpoch;

    private readonly List<SceneAnimation> _pendingFrames = [];
    private readonly Queue<SceneAnimation> _pooledVertexFrames = new();
    private const int PooledVertexFramesRetained = 2;

    public ClientPluginHost? ClientPlugins { get; private set; }
    public bool AmbientEnabled { get; set; } = true;
    internal bool PluginEffectsActive => AmbientEnabled && Scene?.ViewingBasement != true;
    public bool ShadowsEnabled { get; set; } = true;
    public bool BuildGridEnabled { get; set; } = true;
    public int AmbientDebug { get; set; }
    public Vector3? SunOverride { get; set; }
    public float? TimeOverrideSeconds { get; set; }

    private const float HeightTexelsPerTile = 16f;
    private GPUTexture? _heightMapTexture;
    private float _heightMargin = 4f;
    private GPUTexture? _footMapTexture;
    private GPUTexture? _worldShadowColor;
    private GPUTexture? _worldShadowDepth;
    private GPUTexture? _worldShadowBackDepth;
    private GPUTexture? _worldShadowStaticDepth;
    private GPUTexture? _worldShadowStaticBackDepth;
    private string _worldShadowStaticKey = string.Empty;
    private string _worldShadowKey = string.Empty;
    private long _worldShadowSpriteSeq;
    private long _worldStaticShadowSpriteSeq;
    private ulong _lastDynamicSpriteHash;
    private ulong _lastStaticShadowSpriteHash;
    private long _worldShadowAnimSeq;
    private Vector4? _worldHeightFrame;
    private Vector4? _worldFootFrame;
    private SimsSDL.Core.SceneViewport? _worldShadowViewport;
    private GPUTexture? _sceneryShadowColor;
    private GPUTexture? _sceneryShadowDepth;
    private GPUTexture? _emptySceneryDepth;
    private bool _emptySceneryDepthCleared;
    private IReadOnlyList<LotScene.Sprite>? _sceneryProjDecorations;
    private int _sceneryProjOrientation = -1;
    private Vector4? _cachedSceneryFullBounds;
    private IReadOnlyList<LotScene.Sprite>? _sceneryShadowDecorations;
    private string _sceneryShadowKey = string.Empty;
    private (int House, long Generation, int? Orientation, int Margin, int Decorations, Vector2 Origin, float Scale, int Width, int Height) _sceneryShadowKeyInputs;
    private string? _sceneryShadowKeyText;
    private (int House, long Revision, int? Orientation, int ViewLevel, bool Roofs, long SpriteSeq, int Width, int Height) _worldShadowStaticKeyInputs;
    private string? _worldShadowStaticKeyText;
    private long _worldShadowKeyAnimSeq;
    private string? _worldShadowKeyText;
    private enum ShadowItemFilter { All, StaticOnly, DynamicOnly }
    private GPUTexture? _overheadMap;
    private int _uploadedOverheadWidth;
    private int _uploadedOverheadHeight;
    private ulong _uploadedOverheadHash;
    private GPUTexture? _emptyOverhead;
    private GPUTexture? _voxelMap;
    private byte[]? _uploadedVoxelPixels;
    private int _uploadedVoxelWidth;
    private int _uploadedVoxelHeight;
    private ulong _uploadedVoxelHash;
    private bool _hasDynamicShadowSprites;
    private GPUTexture? _indoorMask;
    private int _uploadedIndoorWidth;
    private int _uploadedIndoorHeight;
    private ulong _uploadedIndoorHash;
    private float _indoorBase;
    private GPUTexture? _emptyMask;
    private GPUTexture? _groundDepthTexture;
    private (nint Buf, int Count, nint SurBuf, int SurCount, nint Tex, long Rev, float Ox, float Oy, float Scale, float W, float H) _groundDepthCacheKey;
    private ulong? _renderDeltaTicks;
    private GPUTexture? _emptyLiftTexture;
    private GPUTexture? _simMaskTexture;
    private GPUTexture? _emptySimMaskTexture;
    private GPUTexture? _surfaceSourceTexture;
    private GPUTexture? _depthSpritePrepassDepth;
    private GPUTexture? _depthSpriteColorTexture;
    private GPUTexture? _emptyTransparent;
    // The main view and the picture-in-picture camera draw at different sizes in the same frame, so each named
    // plugin target keeps a texture for each of its two latest sizes; a size left unused for a while is released.
    private readonly record struct PluginTargetSizes(GPUTexture? Recent, long RecentUse, GPUTexture? Older, long OlderUse)
    {
        public const long IdleEncodes = 600;
    }

    private long _pluginEncodeCount;

    private readonly Dictionary<(string PackId, string Key), PluginTargetSizes> _pluginRenderTargets = new();
    private readonly Dictionary<(string PackId, string Key), (int Width, int Height, GPUContext.SharedTextureKey Hash, GPUTexture Texture)> _pluginUploadedTextures = new();

    public void SetClientPlugins(ClientPluginHost? clientPlugins)
    {
        if (ReferenceEquals(ClientPlugins, clientPlugins))
            return;
        ClientPlugins = clientPlugins;
        ClearPluginGpuResources();
    }

    private void ClearPluginGpuResources()
    {
        foreach (PluginTargetSizes sizes in _pluginRenderTargets.Values)
        {
            Retire(sizes.Recent);
            Retire(sizes.Older);
        }
        _pluginRenderTargets.Clear();
        foreach (var entry in _pluginUploadedTextures.Values)
            Retire(entry.Texture);
        _pluginUploadedTextures.Clear();
        _lastPluginSceneRevision = -1;
    }

    private readonly Queue<(ulong Frame, IDisposable Resource)> _retiredGpu = new();
    private ulong _frameCounter;
    private bool _disposed;

    public LotRenderer(GPUContext gpu)
    {
        GPU = gpu ?? throw new ArgumentNullException(nameof(gpu));
    }

    public void BeginFrame()
    {
        _frameCounter++;
        DrainRetired(minAge: 3);
    }

    private void Retire(IDisposable? resource)
    {
        if (resource is null)
        {
            return;
        }

        if (_disposed)
        {
            resource.Dispose();
            return;
        }

        _retiredGpu.Enqueue((_frameCounter, resource));
    }

    private void DrainRetired(ulong minAge)
    {
        while (_retiredGpu.TryPeek(out var entry) && _frameCounter - entry.Frame >= minAge)
        {
            _retiredGpu.Dequeue();
            entry.Resource.Dispose();
        }
    }

    private void RetireDistinctBuffers(
        IReadOnlyList<MeshSlice?> slices,
        int startIndex = 0,
        IReadOnlyList<MeshSlice?>? excludeSlices = null)
    {
        if (startIndex >= slices.Count)
        {
            return;
        }

        HashSet<GPUBuffer>? excluded = null;
        if (excludeSlices is { Count: > 0 })
        {
            excluded = new HashSet<GPUBuffer>(ReferenceEqualityComparer.Instance);
            for (int i = 0; i < excludeSlices.Count; i++)
            {
                if (excludeSlices[i] is { Buffer: { } excludedBuffer })
                {
                    excluded.Add(excludedBuffer);
                }
            }
        }

        HashSet<GPUBuffer>? seen = null;
        for (int i = startIndex; i < slices.Count; i++)
        {
            if (slices[i] is not { Buffer: { } buffer })
            {
                continue;
            }

            if (Array.IndexOf(_dynamicMeshRing, buffer) >= 0 ||
                (excluded is not null && excluded.Contains(buffer)))
            {
                continue;
            }

            seen ??= new HashSet<GPUBuffer>(ReferenceEqualityComparer.Instance);
            if (seen.Add(buffer))
            {
                Retire(buffer);
            }
        }
    }

    private void RetireDistinctTextures(IEnumerable<GPUTexture> textures)
    {
        HashSet<GPUTexture>? seen = null;
        foreach (GPUTexture texture in textures)
        {
            seen ??= new HashSet<GPUTexture>(ReferenceEqualityComparer.Instance);
            if (seen.Add(texture))
            {
                Retire(texture);
            }
        }
    }

    private void RetirePreview(PreviewMeshes preview)
    {
        var seen = new HashSet<IDisposable>(ReferenceEqualityComparer.Instance);
        foreach (GPUBuffer? buffer in preview.Buffers)
        {
            if (buffer is not null && seen.Add(buffer))
            {
                Retire(buffer);
            }
        }

        foreach (GPUTexture texture in preview.Textures)
        {
            if (seen.Add(texture))
            {
                Retire(texture);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        ClearFinishPreview();
        _disposed = true;
        var all = new HashSet<IDisposable>(ReferenceEqualityComparer.Instance);
        while (_retiredGpu.TryDequeue(out var entry))
        {
            all.Add(entry.Resource);
        }

        static void Collect(HashSet<IDisposable> set, IDisposable? resource)
        {
            if (resource is not null)
            {
                set.Add(resource);
            }
        }

        foreach (var neighbor in _neighborLots)
        {
            Collect(all, neighbor.Color);
            Collect(all, neighbor.Depth);
        }
        _neighborLots.Clear();
        foreach (var light in _neighborWindows)
            Collect(all, light.Color);
        _neighborWindows.Clear();
        Collect(all, _neighborWindowDepth);
        Collect(all, _terrainBuffer);
        Collect(all, _surroundingsTerrain);
        Collect(all, _surroundingsRoadBuffer);
        Collect(all, _surroundingsSurfaceMask);
        Collect(all, _placementBuffer);
        Collect(all, _upperPlacementBuffer);
        Collect(all, _buildGridLevel1Buffer);
        Collect(all, _buildGridLevel2Buffer);
        Collect(all, _buildGridFoundationBuffer);
        Collect(all, _floorBrushBuffer);
        Collect(all, _floorBrushTexture);
        Collect(all, _depthResetBuffer);
        Collect(all, _depthResetTexture);
        Collect(all, _heightMapTexture);
        Collect(all, _footMapTexture);
        Collect(all, _worldShadowColor);
        Collect(all, _worldShadowDepth);
        Collect(all, _worldShadowBackDepth);
        Collect(all, _worldShadowStaticDepth);
        Collect(all, _worldShadowStaticBackDepth);
        Collect(all, _sceneryShadowColor);
        Collect(all, _sceneryShadowDepth);
        Collect(all, _emptySceneryDepth);
        Collect(all, _overheadMap);
        Collect(all, _emptyOverhead);
        Collect(all, _voxelMap);
        Collect(all, _indoorMask);
        Collect(all, _emptyMask);
        Collect(all, _groundDepthTexture);
        Collect(all, _emptyLiftTexture);
        Collect(all, _simMaskTexture);
        Collect(all, _emptySimMaskTexture);
        Collect(all, _surfaceInfoTexture);
        Collect(all, _drawnDepth);
        Collect(all, _surfaceSourceTexture);
        Collect(all, _depthSpritePrepassDepth);
        Collect(all, _depthSpriteColorTexture);
        Collect(all, _emptyTransparent);

        foreach (MeshSlice? slice in _meshSlices) Collect(all, slice?.Buffer);
        foreach (MeshSlice? slice in _staticMeshSlices) Collect(all, slice?.Buffer);
        foreach (GPUBuffer? ring in _dynamicMeshRing) Collect(all, ring);
        foreach (GPUBuffer? ring in _overlayBatchRing) Collect(all, ring);
        foreach (GPUBuffer? ring in _depthStampBatchRing) Collect(all, ring);
        foreach (GPUBuffer? ring in _depthColorBatchRing) Collect(all, ring);
        foreach (GPUTexture tex in _sceneTextures) all.Add(tex);
        foreach (SpriteAtlasPage page in _spriteAtlasPages)
        {
            all.Add(page.Color);
            all.Add(page.Depth);
        }
        foreach (GPUTexture tex in _cachedTextures.Values) all.Add(tex);
        foreach (var entry in _lotTextureLru.Values) all.Add(entry.Texture);
        foreach (GPUTexture tex in _dynamicTextureCache.Values) all.Add(tex);
        foreach (PluginTargetSizes sizes in _pluginRenderTargets.Values)
        {
            if (sizes.Recent is { } recent) all.Add(recent);
            if (sizes.Older is { } older) all.Add(older);
        }
        foreach (var entry in _pluginUploadedTextures.Values) all.Add(entry.Texture);
        foreach (GPUTexture tex in _ghostTextures) all.Add(tex);
        foreach (GPUTexture tex in _buildCursorTextures) all.Add(tex);
        foreach (GPUTexture tex in _wallPaintTextures) all.Add(tex);
        foreach (var entry in _uiTextures.Values) all.Add(entry.Texture);
        foreach (PreviewMeshes preview in _previews.Values)
        {
            foreach (GPUBuffer? b in preview.Buffers) Collect(all, b);
            foreach (GPUTexture t in preview.Textures) all.Add(t);
        }

        _sceneTextures = [];
        _cachedTextures = [];
        _lotTextureLru.Clear();
        _lotTextureLruOrder.Clear();
        _lotTextureLruNodes.Clear();
        _lotTextureLruBytes = 0;
        _dynamicTextureCache.Clear();
        _pluginRenderTargets.Clear();
        _pluginUploadedTextures.Clear();
        _uiTextures.Clear();
        _previews.Clear();
        _ghostPixels = null;
        _ghostTextures = [];
        _ghostTextureKeys = [];
        _buildCursorTextures = [];
        _buildCursorTextureKeys = [];
        _wallPaintTextures = [];
        _wallPaintTextureKeys = [];
        _wallPaintByWall.Clear();
        _cachedObjectHit = null;
        _cachedWallHit = null;
        _uploadedVoxelPixels = null;
        _uploadedVoxelWidth = 0;
        _uploadedVoxelHeight = 0;
        _uploadedVoxelHash = 0;
        _uploadedOverheadWidth = 0;
        _uploadedOverheadHeight = 0;
        _uploadedOverheadHash = 0;
        _uploadedIndoorWidth = 0;
        _uploadedIndoorHeight = 0;
        _uploadedIndoorHash = 0;
        _hasDynamicShadowSprites = false;
        _staticDynamicShadowSpriteIndices = [];
        _dynamicShadowSpriteIndices.Clear();
        _dynamicShadowSpriteIndicesScratch.Clear();
        _surroundingsRoads = [];
        _surroundingsSurfaceMask = null;
        _surroundingsDecorations = [];
        _surroundingsScenery = [];
        _surroundingsMargin = 0;
        _surroundingsGeneration++;
        _sceneryProjDecorations = null;
        _sceneryShadowDecorations = null;
        _sceneryShadowKey = string.Empty;
        _emptySceneryDepthCleared = false;
        _meshSlices = [];
        _staticMeshSlices = [];
        _floorDepth = null;
        _dynamicMeshHashes.Clear();
        _dynamicMeshHashesScratch.Clear();
        _lastPluginSceneRevision = -1;
        _lastPluginVoxelPixels = null;
        _lastPluginDynMeshes.Clear();
        _lastPluginDynSprites.Clear();
        _lastPlantCount = 0;
        Array.Clear(_depthStampBatchRing);
        Array.Clear(_depthColorBatchRing);
        _depthSpriteColorIsBlank = false;

        foreach (IDisposable resource in all)
        {
            resource.Dispose();
        }
    }

    public bool IsLoadingScene => _sceneLoadsInFlight > 0;
    public long SceneRevisionNumber => _sceneRevision;
    public long AnimationSequenceNumber => _animationSequence;
    public int ViewLevel => Scene?.SelectedLevel ?? 1;
    public bool RoofsVisible => Scene?.RoofsVisible ?? false;
    public int StoryCount => Scene?.Stories ?? 2;
    public SimsSDL.Core.LotCamera CameraOrientation => Scene?.Camera ?? SimsSDL.Core.LotCamera.TopLeft;

    public void UploadOverlay()
    {
        if (_placementDirty)
        {
            _placementDirty = false;
            Retire(_placementBuffer);
            _placementBuffer = GPU.MakeStorageBuffer(_placementVertices);
            Retire(_upperPlacementBuffer);
            _upperPlacementBuffer = _upperPlacementVertices.Length > 0
                ? GPU.MakeStorageBuffer(_upperPlacementVertices)
                : null;
        }

        if (_ghostPixels is { } ghostPixels)
        {
            _ghostPixels = null;
            RetireDistinctTextures(_ghostTextures);
            _ghostTextures = GPU.UploadTextures(ghostPixels);
        }

        if (_buildGridDirty)
        {
            _buildGridDirty = false;
            RebuildBuildGridBuffers();
        }

        if (_floorBrushDirty)
        {
            _floorBrushDirty = false;
            Retire(_floorBrushBuffer);
            _floorBrushBuffer = GPU.MakeStorageBuffer(_floorBrushVertices);
            if (_floorBrushPixels is { } pixels)
            {
                _floorBrushPixels = null;
                Retire(_floorBrushTexture);
                ReadOnlySpan<bool> floorBrushMip = [true];
                var uploaded = GPU.UploadTextures([(pixels.Width, pixels.Height, pixels.Depth8, pixels.Pixels)], floorBrushMip);
                _floorBrushTexture = uploaded.Count > 0 ? uploaded[0] : null;
            }
            else if (_floorBrushTextureKey is null)
            {
                Retire(_floorBrushTexture);
                _floorBrushTexture = null;
            }
        }

        if (_buildCursorPixels is { } cursorPixels)
        {
            _buildCursorPixels = null;
            RetireDistinctTextures(_buildCursorTextures);
            _buildCursorTextures = GPU.UploadTextures(cursorPixels);
        }

        if (_wallPaintPixels is { } wallPixels)
        {
            _wallPaintPixels = null;
            RetireDistinctTextures(_wallPaintTextures);
            _wallPaintTextures = GPU.UploadTextures(wallPixels);
        }

        long frame = ++_uiOverlayFrame;
        List<UITexture> uploads = _uiUploadsScratch;
        uploads.Clear();
        _uiUploadSeenScratch.Clear();

        for (int i = 0; i < Overlay.Count; i++)
        {
            UITexture texture = Overlay[i].Texture;
            ref var cached = ref CollectionsMarshal.GetValueRefOrNullRef(_uiTextures, texture);
            if (!Unsafe.IsNullRef(ref cached))
            {
                if (cached.LastUsed == frame)
                {
                    continue;
                }

                if (cached.Version == texture.Version)
                {
                    cached.LastUsed = frame;
                    continue;
                }

                Retire(cached.Texture);
                _uiTextures.Remove(texture);
            }

            if (_uiUploadSeenScratch.Add(texture))
            {
                uploads.Add(texture);
            }
        }

        if (uploads.Count > 0)
        {
            var imageBatch = new (int Width, int Height, bool Depth8, byte[] Pixels)[uploads.Count];
            var mipFlags = new bool[uploads.Count];
            for (int i = 0; i < uploads.Count; i++)
            {
                UITexture u = uploads[i];
                imageBatch[i] = (u.Width, u.Height, false, u.Pixels);
                mipFlags[i] = u.Width > 1 && u.Height > 1;
            }

            IReadOnlyList<GPUTexture> uploadedTextures = GPU.UploadTextures(imageBatch, mipFlags);
            for (int i = 0; i < uploads.Count; i++)
            {
                UITexture source = uploads[i];
                _uiTextures[source] = (source.Version, uploadedTextures[i], frame);
            }
        }

        if (uploads.Count > 0 || (frame & 15) == 0)
        {
            EvictIdleUiTextures(frame);
        }
    }

    private void EvictIdleUiTextures(long frame)
    {
        List<(long LastUsed, UITexture Key)> idle = _uiIdleScratch;
        idle.Clear();
        foreach (var (key, entry) in _uiTextures)
        {
            if (entry.LastUsed != frame)
            {
                idle.Add((entry.LastUsed, key));
            }
        }

        if (idle.Count > MaxIdleUiTextures)
        {
            idle.Sort(static (a, b) => a.LastUsed.CompareTo(b.LastUsed));
        }

        int excess = idle.Count - MaxIdleUiTextures;
        for (int i = 0; i < idle.Count; i++)
        {
            var (lastUsed, key) = idle[i];
            if (i < excess || frame - lastUsed > UiTextureGraceFrames)
            {
                if (_uiTextures.Remove(key, out var evicted))
                {
                    Retire(evicted.Texture);
                }
            }
        }
        idle.Clear();
    }

    private SimsSDL.Core.SceneLighting? ActiveLighting(LotScene scene) => LightingEnabled ? LightingOverride ?? scene.Lighting : null;

    internal SimsSDL.Core.SceneLighting? LightingOverride { get; set; }

    internal bool SuppressVanillaLightingActive => LightingEnabled && PluginEffectsActive && ClientPlugins?.SuppressVanillaRoomLighting == true;

    internal bool HasActiveRenderPasses => DrawsLot && PluginEffectsActive && ClientPlugins?.HasActiveRenderPasses == true;

    private static Vector4 SrgbTintToLinear(Vector4 srgb) =>
        new(SrgbChannelToLinear(srgb.X), SrgbChannelToLinear(srgb.Y), SrgbChannelToLinear(srgb.Z), srgb.W);

    internal Vector4 EffectiveOutsideTint(SimsSDL.Core.SceneLighting? lighting) =>
        SuppressVanillaLightingActive ? Vector4.One : SrgbTintToLinear(lighting?.Outside.Multiplier ?? Vector4.One);

    internal Vector4 EffectiveRoomTint(SimsSDL.Core.SceneLighting? lighting, int? room) =>
        SuppressVanillaLightingActive ? Vector4.One : SrgbTintToLinear(lighting?.Multiplier(room) ?? Vector4.One);

    private static (int Width, int Height, bool Depth8, byte[] Pixels) PrepareUpload(LotScene.Texture image, byte[] data)
    {
        bool depth8 = string.Equals(image.Encoding, "depth8", StringComparison.Ordinal);
        return (
            image.Width,
            image.Height,
            depth8,
            depth8 ? data : SpritePixels.PremultipliedSRGB(data, decontaminateEdges: !image.ProjectedArt, width: image.Width, height: image.Height));
    }

    private string? _animationTexturePathRoot;
    private readonly Dictionary<string, string> _animationTexturePaths = new(StringComparer.Ordinal);

    private string AnimationTexturePath(string rootDir, string file)
    {
        if (!string.Equals(_animationTexturePathRoot, rootDir, StringComparison.Ordinal) || _animationTexturePaths.Count > 4096)
        {
            _animationTexturePaths.Clear();
            _animationTexturePathRoot = rootDir;
        }
        if (!_animationTexturePaths.TryGetValue(file, out var path))
            _animationTexturePaths[file] = path = CacheTexturePath(rootDir, file);
        return path;
    }

    private static string CacheTexturePath(string rootDir, string file) =>
        Path.GetFullPath(Path.Combine(rootDir, file.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));

    private static string ResolveRealPath(string path) => LotScene.ResolveRealPath(path);

    private static readonly SemaphoreSlim s_bgLoadGate = new(4, 4);

    // Open World: adds the live scenes of the neighbor lots open beside this one to every scene of the open lot
    // (see LiveController.MergeNeighborScenes). Called on the loading thread.
    internal static Func<LotScene, string, LotScene>? SceneMerger { get; set; }

    // Open World: puts the open neighbors' latest frames into each frame of the open lot (see LiveController).
    internal static Func<LotScene, SceneAnimation, SceneAnimation>? AnimationMerger { get; set; }

    // Latest animation frame of each open neighbor, as the simulation sent it.
    internal static readonly System.Collections.Concurrent.ConcurrentDictionary<int, SceneAnimation> NeighborFrames = new();

    // Object ids of an open neighbor's pieces drawn in the open lot's scene: never the open lot's own.
    internal const int NeighborObjectIdBase = 1_000_000;

    // The open lot's last scene as read, before any neighbor was added: the scene is put together again from it
    // when an open neighbor changes, without reading it again (its file may already be gone).
    private static (string Path, LotScene Scene, string PixelRoot)? s_lastOwnScene;
    private static readonly object s_lastOwnSceneLock = new();

    // Set while the open lot's scene is put together again with its neighbors: that path is not read again.
    internal static volatile string? RemergeOwnScenePath;

    private static (LotScene Scene, string PixelRoot) LoadMergedScene(string path)
    {
        (LotScene Scene, string PixelRoot) loaded;
        (string Path, LotScene Scene, string PixelRoot)? cached;
        lock (s_lastOwnSceneLock) cached = s_lastOwnScene;
        if (cached is { } last && last.Path == path && RemergeOwnScenePath == path)
            loaded = (last.Scene, last.PixelRoot);
        else
        {
            loaded = LotScene.LoadMetadataWithRoot(path);
            if (!loaded.Scene.LotThumbnail)
                lock (s_lastOwnSceneLock) s_lastOwnScene = (path, loaded.Scene, loaded.PixelRoot);
        }
        if (SceneMerger is { } merger && !loaded.Scene.LotThumbnail)
        {
            try
            {
                loaded = (merger(loaded.Scene, loaded.PixelRoot), loaded.PixelRoot);
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Open World: neighbor scenes not added: {ex.Message}");
            }
        }
        return loaded;
    }

    public void LoadScene(string path, long revision = 0)
    {
        var loaded = LoadMergedScene(path);
        PreparedScene prepared = PrepareSceneOrOwn(ref loaded, path, SnapshotCachedTextureSpecs(), deferMasks: false, gpu: GPU);
        GPU.BatchingUploads(() => Install(prepared, path, revision));
    }

    internal static (object Prepared, LotScene Scene) PrepareSceneForThumbnail(string path)
    {
        var loaded = LotScene.LoadMetadataWithRoot(path);
        PreparedScene prepared = PrepareScene(loaded, path, new Dictionary<string, (int Width, int Height, bool Depth8, PickerAlphaMask? Mask)>(), deferMasks: true);
        return (prepared, loaded.Scene);
    }

    internal void InstallPreparedThumbnailScene(object prepared, string path)
    {
        GPU.BatchingUploads(() => Install((PreparedScene)prepared, path, revision: 0));
    }

    private Dictionary<string, (int Width, int Height, bool Depth8, PickerAlphaMask? Mask)> SnapshotCachedTextureSpecs()
    {
        var specs = new Dictionary<string, (int Width, int Height, bool Depth8, PickerAlphaMask? Mask)>(_cachedTextures.Count + _lotTextureLru.Count + _dynamicTextureCache.Count);
        foreach (var (key, entry) in _lotTextureLru)
        {
            if (entry.Mask.HasValue)
            {
                specs[key] = (entry.Texture.Width, entry.Texture.Height, entry.Texture.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM, entry.Mask);
            }
        }

        foreach (var (key, tex) in _dynamicTextureCache)
        {
            PickerAlphaMask? mask = _dynamicMaskCache.TryGetValue(key, out var dynMask) ? dynMask : null;
            if (mask.HasValue)
            {
                specs[key] = (tex.Width, tex.Height, tex.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM, mask);
            }
        }

        foreach (var (key, tex) in _cachedTextures)
        {
            PickerAlphaMask? mask = _cachedMasks.TryGetValue(key, out var cachedMask) ? cachedMask : null;
            if (mask.HasValue)
            {
                specs[key] = (tex.Width, tex.Height, tex.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM, mask);
            }
        }

        return specs;
    }

    private static long EstimateTextureVramBytes(GPUTexture tex)
    {
        long bpp = tex.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM ? 1L : 4L;
        long baseBytes = Math.Max(1L, (long)tex.Width * tex.Height * bpp);
        return tex.NumLevels > 1 ? (baseBytes * 4L) / 3L : baseBytes;
    }

    private void AddToLotTextureLru(string key, GPUTexture texture, PickerAlphaMask? mask)
    {
        if (texture.Handle == nint.Zero)
            return;
        if (_lotTextureLru.TryGetValue(key, out var existing))
        {
            if (ReferenceEquals(existing.Texture, texture))
            {
                if (_lotTextureLruNodes.TryGetValue(key, out var node))
                {
                    _lotTextureLruOrder.Remove(node);
                    _lotTextureLruOrder.AddLast(node);
                }
                if (mask.HasValue && !existing.Mask.HasValue)
                    _lotTextureLru[key] = (texture, mask, existing.EstimatedBytes);
                return;
            }
            RemoveFromLotTextureLru(key, retire: true);
        }

        long bytes = EstimateTextureVramBytes(texture);
        _lotTextureLru[key] = (texture, mask, bytes);
        var newNode = _lotTextureLruOrder.AddLast(key);
        _lotTextureLruNodes[key] = newNode;
        _lotTextureLruBytes += bytes;
    }

    private void RemoveFromLotTextureLru(string key, bool retire)
    {
        if (_lotTextureLru.Remove(key, out var entry))
        {
            _lotTextureLruBytes -= entry.EstimatedBytes;
            if (_lotTextureLruNodes.Remove(key, out var node))
                _lotTextureLruOrder.Remove(node);
            if (retire && !IsTextureReferencedByActiveCaches(entry.Texture))
                Retire(entry.Texture);
        }
    }

    private void TrimLotTextureLru(HashSet<GPUTexture>? protectedTextures = null)
    {
        while (_lotTextureLruBytes > MaxLotTextureLruBytes && _lotTextureLruOrder.First is { } oldest)
        {
            string key = oldest.Value;
            _lotTextureLruOrder.RemoveFirst();
            _lotTextureLruNodes.Remove(key);
            if (_lotTextureLru.Remove(key, out var entry))
            {
                _lotTextureLruBytes -= entry.EstimatedBytes;
                if ((protectedTextures is null || !protectedTextures.Contains(entry.Texture)) &&
                    !IsTextureReferencedByActiveCaches(entry.Texture))
                {
                    Retire(entry.Texture);
                }
            }
        }
    }

    private void ClearLotTextureLru(HashSet<GPUTexture>? protectedTextures = null)
    {
        foreach (var entry in _lotTextureLru.Values)
        {
            if ((protectedTextures is null || !protectedTextures.Contains(entry.Texture)) &&
                !IsTextureReferencedByActiveCaches(entry.Texture))
            {
                Retire(entry.Texture);
            }
        }
        _lotTextureLru.Clear();
        _lotTextureLruOrder.Clear();
        _lotTextureLruNodes.Clear();
        _lotTextureLruBytes = 0;
    }

    private bool IsTextureReferencedByActiveCaches(GPUTexture target)
    {
        foreach (GPUTexture tex in _sceneTextures)
            if (ReferenceEquals(tex, target)) return true;
        foreach (GPUTexture tex in _cachedTextures.Values)
            if (ReferenceEquals(tex, target)) return true;
        foreach (GPUTexture tex in _dynamicTextureCache.Values)
            if (ReferenceEquals(tex, target)) return true;
        return false;
    }

    // Open World: a neighbor's picture caught while the simulation rewrites it does not cost the open lot its
    // scene: the lot is read again on its own (the neighbor comes back with the next put-together scene).
    private static PreparedScene PrepareSceneOrOwn(ref (LotScene Scene, string PixelRoot) loaded, string path,
        Dictionary<string, (int Width, int Height, bool Depth8, PickerAlphaMask? Mask)> cachedSpecs, bool deferMasks, GPUContext? gpu)
    {
        try
        {
            return PrepareScene(loaded, path, cachedSpecs, deferMasks, gpu);
        }
        catch (Exception ex) when (loaded.Scene.AttachedTextureCount > 0)
        {
            AppLog.Warn($"Open World: scene drawn without its neighbors this time: {ex.Message}");
            (LotScene Scene, string PixelRoot)? own = null;
            lock (s_lastOwnSceneLock)
                if (s_lastOwnScene is { } last && last.Path == path) own = (last.Scene, last.PixelRoot);
            loaded = own ?? LotScene.LoadMetadataWithRoot(path);
            return PrepareScene(loaded, path, cachedSpecs, deferMasks, gpu);
        }
    }

    private static PreparedScene PrepareScene(
        (LotScene Scene, string PixelRoot) loaded,
        string path,
        Dictionary<string, (int Width, int Height, bool Depth8, PickerAlphaMask? Mask)> cachedSpecs,
        bool deferMasks = false,
        GPUContext? gpu = null)
    {
        string rootDir = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        var masks = deferMasks ? [] : new PickerAlphaMask[loaded.Scene.Textures.Count];
        List<int> workIndices = [];
        for (int index = 0; index < loaded.Scene.Textures.Count; index++)
        {
            LotScene.Texture image = loaded.Scene.Textures[index];
            string key = CacheTexturePath(rootDir, image.File);
            bool isDepth = string.Equals(image.Encoding, "depth8", StringComparison.Ordinal);
            if (cachedSpecs.TryGetValue(key, out var spec) &&
                spec.Width == image.Width &&
                spec.Height == image.Height &&
                spec.Depth8 == isDepth &&
                (deferMasks || spec.Mask.HasValue))
            {
                if (!deferMasks)
                    masks[index] = spec.Mask!.Value;
                continue;
            }

            workIndices.Add(index);
        }

        var preparedUploads = new Dictionary<int, (int Width, int Height, bool Depth8, byte[] Pixels)>(workIndices.Count);
        var uploadKeys = new Dictionary<int, GPUContext.SharedTextureKey>(workIndices.Count);
        if (workIndices.Count > 0)
        {
            var workTextures = new List<LotScene.Texture>(workIndices.Count);
            for (int i = 0; i < workIndices.Count; i++)
                workTextures.Add(loaded.Scene.Textures[workIndices[i]]);
            List<byte[]> workPixels = LotScene.ReadPixelsFromResolvedRoot(workTextures, loaded.PixelRoot);

            if (workIndices.Count >= 8)
            {
                var slots = new (int Width, int Height, bool Depth8, byte[] Pixels)[workIndices.Count];
                var keys = new GPUContext.SharedTextureKey[workIndices.Count];
                Exception? firstError = null;
                Parallel.For(0, workIndices.Count, i =>
                {
                    int texIndex = workIndices[i];
                    try
                    {
                        var info = loaded.Scene.Textures[texIndex];
                        var raw = workPixels[i];
                        if (!deferMasks)
                            masks[texIndex] = PickerAlphaMask.FromTexture(info, raw);
                        var prep = PrepareUpload(info, raw);
                        bool wantsMip = !prep.Depth8 && (prep.Width > 1 || prep.Height > 1);
                        var k = GPUContext.ComputeContentKey(prep.Width, prep.Height, prep.Depth8, wantsMip, prep.Pixels);
                        keys[i] = k;
                        if (gpu is null || !gpu.ContainsSharedTexture(k))
                            slots[i] = prep;
                    }
                    catch (Exception ex)
                    {
                        Interlocked.CompareExchange(ref firstError, ex, null);
                    }
                });

                if (firstError is not null)
                {
                    ExceptionDispatchInfo.Capture(firstError).Throw();
                }

                for (int i = 0; i < workIndices.Count; i++)
                {
                    int texIdx = workIndices[i];
                    if (slots[i].Pixels is not null)
                        preparedUploads[texIdx] = slots[i];
                    uploadKeys[texIdx] = keys[i];
                }
            }
            else
            {
                for (int i = 0; i < workIndices.Count; i++)
                {
                    int texIndex = workIndices[i];
                    var info = loaded.Scene.Textures[texIndex];
                    var raw = workPixels[i];
                    if (!deferMasks)
                        masks[texIndex] = PickerAlphaMask.FromTexture(info, raw);
                    var prep = PrepareUpload(info, raw);
                    bool wantsMip = !prep.Depth8 && (prep.Width > 1 || prep.Height > 1);
                    var k = GPUContext.ComputeContentKey(prep.Width, prep.Height, prep.Depth8, wantsMip, prep.Pixels);
                    uploadKeys[texIndex] = k;
                    if (gpu is null || !gpu.ContainsSharedTexture(k))
                        preparedUploads[texIndex] = prep;
                }
            }
        }

        List<SceneDrawItem> drawItems = SceneDrawItem.Ordered(loaded.Scene);
        IReadOnlyList<LotScene.Mesh> allMeshes = loaded.Scene.Meshes ?? [];
        Vector4[] allMeshBounds = ScenePicker.ComputeMeshBounds(allMeshes);
        List<LotScene.Mesh> staticMeshes = allMeshes.Where(m => m.ObjectID == 0).ToList();
        Vector4[] staticMeshBounds = ScenePicker.ComputeMeshBounds(staticMeshes);
        GroundTilePicker? groundPicker = deferMasks ? null : GroundTilePicker.Create(loaded.Scene);

        return new PreparedScene
        {
            Scene = loaded.Scene,
            Masks = masks,
            PreparedUploads = preparedUploads,
            UploadKeys = uploadKeys,
            DeferredMasks = deferMasks,
            DrawItems = drawItems,
            AllMeshBounds = allMeshBounds,
            StaticMeshBounds = staticMeshBounds,
            GroundPicker = groundPicker,
        };
    }

    public void ResetSceneRevisionTracking()
    {
        _sceneLoadEpoch++;
        _newestRequestedRevision = 0;
        _pendingFrames.Clear();
        AnimationFramesTaken?.Invoke();
    }

    public void LoadSceneInBackground(string path, long revision, Action<Exception?> loaded)
    {
        long epoch = _sceneLoadEpoch;
        _newestRequestedRevision = Math.Max(_newestRequestedRevision, revision);
        _sceneLoadsInFlight += 1;
        var cachedSpecs = SnapshotCachedTextureSpecs();
        const bool deferMasks = false;
        GPUContext gpu = GPU;
        LotScene? previousScene = Scene;
        // Compared with the scene as it arrived: Scene is rebuilt by each frame without the lot's street tiles,
        // so its floors never matched the next scene's and the town's scenery was rebuilt at every change.
        LotScene? previousInstalled = _installedScene ?? Scene;
        int surroundingsMargin = _lastAmbientCanvas is { } ambientCanvas ? SurroundingsMargin(ambientCanvas) : 0;
        _ = Task.Run(async () =>
        {
            PreparedScene? prepared = null;
            Exception? decodeError = null;
            await s_bgLoadGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (epoch == _sceneLoadEpoch && revision >= _newestRequestedRevision)
                {
                    var decoded = LoadMergedScene(path);
                    Task<SimsSDL.Core.LotSurroundings>? surroundings =
                        surroundingsMargin > 0 && (previousInstalled is null || !CanReuseSurroundings(previousInstalled, decoded.Scene) || MissingStreets(decoded.Scene))
                            ? Task.Run(() => new SimsSDL.Core.LotSurroundings(decoded.Scene, surroundingsMargin))
                            : null;
                    prepared = PrepareSceneOrOwn(ref decoded, path, cachedSpecs, deferMasks, gpu);
                    if (surroundings is not null)
                    {
                        try
                        {
                            prepared.Surroundings = (surroundingsMargin, await surroundings.ConfigureAwait(false));
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
            }
            catch (Exception error)
            {
                decodeError = error;
            }
            finally
            {
                s_bgLoadGate.Release();
            }

            MainThreadDispatcher.Post(() =>
            {
                _sceneLoadsInFlight -= 1;
                if (epoch != _sceneLoadEpoch || revision < _newestRequestedRevision || (decodeError is null && prepared is null))
                {
                    return;
                }

                try
                {
                    if (decodeError is not null)
                    {
                        loaded(decodeError);
                        return;
                    }

                    GPU.BatchingUploads(() => Install(prepared!, path, revision));
                    loaded(null);
                }
                catch (Exception error)
                {
                    loaded(error);
                }
            });
        });
    }

    private void CacheDynamicTexture(GPUTexture texture, PickerAlphaMask mask, string key)
    {
        if (!_dynamicTextureCache.ContainsKey(key))
        {
            _dynamicTextureOrder.Add(key);
            if (_dynamicTextureOrder.Count > MaxCachedDynamicTextures)
            {
                int overflow = _dynamicTextureOrder.Count - MaxCachedDynamicTextures;
                for (int i = 0; i < overflow; i++)
                {
                    string evicted = _dynamicTextureOrder[i];
                    if (_dynamicTextureCache.Remove(evicted, out var evictedTex) &&
                        !IsTextureReferencedOutsideDynamicCache(evictedTex))
                    {
                        Retire(evictedTex);
                    }
                    _dynamicMaskCache.Remove(evicted);
                }

                _dynamicTextureOrder.RemoveRange(0, overflow);
            }
        }

        _dynamicTextureCache[key] = texture;
        _dynamicMaskCache[key] = mask;
    }

    private bool IsTextureReferencedOutsideDynamicCache(GPUTexture target)
    {
        foreach (GPUTexture tex in _sceneTextures)
        {
            if (ReferenceEquals(tex, target)) return true;
        }

        foreach (GPUTexture tex in _cachedTextures.Values)
        {
            if (ReferenceEquals(tex, target)) return true;
        }

        foreach (var entry in _lotTextureLru.Values)
        {
            if (ReferenceEquals(entry.Texture, target)) return true;
        }

        return false;
    }

    // The first scene of a lot can come before its street tiles do: the scenery built from it has no streets
    // round the lot. Once a scene with street tiles arrives, the scenery is built again.
    private bool MissingStreets(LotScene next) =>
        _surroundingsMargin > 0 && _surroundingsRoads.Count == 0 && StreetFloorCount(next) > _builtStreetTiles;
    private int _builtStreetTiles;
    // The scene as it arrived. Scene itself is rebuilt by each animation frame from the drawn meshes, which leave
    // out the lot's street tiles the town's streets are drawn over: scenery built from it would have no streets.
    private LotScene? _installedScene;

    internal static int StreetFloorCount(LotScene scene)
    {
        int count = 0;
        if (scene.Meshes is { } meshes)
            foreach (var mesh in meshes)
                if ((mesh.Level ?? 1) == 1 && mesh.Floor is { Half: 0, Pattern: >= 9 and <= 12 })
                    count++;
        return count;
    }

    private static bool CanReuseSurroundings(LotScene previous, LotScene next)
    {
        // The town's streets were not known (or changed) when the scenery was last built.
        if (SimsSDL.Core.LotSurroundings.LastBuiltGeneration != SimsSDL.Core.NeighborhoodLayout.Generation)
            return false;
        if (previous.House != next.House ||
            previous.TerrainFrost != next.TerrainFrost ||
            previous.LotWidth != next.LotWidth ||
            previous.LotHeight != next.LotHeight ||
            previous.Camera != next.Camera ||
            previous.OriginX != next.OriginX ||
            previous.OriginY != next.OriginY ||
            previous.Width != next.Width ||
            previous.Height != next.Height)
        {
            return false;
        }

        if (!LotSurroundings.SameTerrainBoundary(previous, next) ||
            !ReadOnlyListSequenceEqual(previous.SceneryTypes, next.SceneryTypes))
        {
            return false;
        }

        return Level1FloorsEqual(previous.Meshes, next.Meshes);
    }

    private static bool ReadOnlyListSequenceEqual<T>(IReadOnlyList<T>? a, IReadOnlyList<T>? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null || a.Count != b.Count) return false;
        var cmp = EqualityComparer<T>.Default;
        for (int i = 0; i < a.Count; i++)
        {
            if (!cmp.Equals(a[i], b[i])) return false;
        }

        return true;
    }

    private static bool Level1FloorsEqual(IReadOnlyList<LotScene.Mesh>? a, IReadOnlyList<LotScene.Mesh>? b)
    {
        int ac = a?.Count ?? 0;
        int bc = b?.Count ?? 0;
        int ai = 0;
        int bi = 0;
        while (true)
        {
            while (ai < ac && !(a![ai].Floor is not null && (a[ai].Level ?? 1) == 1)) ai++;
            while (bi < bc && !(b![bi].Floor is not null && (b[bi].Level ?? 1) == 1)) bi++;
            if (ai >= ac || bi >= bc)
                return ai >= ac && bi >= bc;
            if (!Equals(a![ai].Floor, b![bi].Floor))
                return false;
            ai++;
            bi++;
        }
    }

    private bool TryRemapSurroundingsTextures(
        LotScene previousScene,
        Dictionary<string, int> fileMap,
        out List<(LotScene.Mesh Mesh, MeshSlice Slice)> remappedRoads,
        out List<LotScene.Sprite> remappedDecorations)
    {
        remappedRoads = [];
        remappedDecorations = [];
        IReadOnlyList<LotScene.Texture> prevTextures = previousScene.Textures;

        bool TryMap(int oldIndex, out int newIndex)
        {
            if ((uint)oldIndex >= (uint)prevTextures.Count)
            {
                newIndex = -1;
                return false;
            }

            return fileMap.TryGetValue(prevTextures[oldIndex].File, out newIndex);
        }

        bool TryMapOptional(int? oldIndex, out int? newIndex)
        {
            if (oldIndex is not int idx)
            {
                newIndex = null;
                return true;
            }

            if (!TryMap(idx, out int mapped))
            {
                newIndex = null;
                return false;
            }

            newIndex = mapped;
            return true;
        }

        bool TryMapZoom(LotScene.ZoomImage? zoom, out LotScene.ZoomImage? mappedZoom)
        {
            if (zoom is null)
            {
                mappedZoom = null;
                return true;
            }

            if (!TryMap(zoom.Texture, out int tex) || !TryMapOptional(zoom.DepthTexture, out int? depthTex))
            {
                mappedZoom = null;
                return false;
            }

            mappedZoom = tex == zoom.Texture && depthTex == zoom.DepthTexture
                ? zoom
                : zoom with { Texture = tex, DepthTexture = depthTex };
            return true;
        }

        remappedRoads = new List<(LotScene.Mesh Mesh, MeshSlice Slice)>(_surroundingsRoads.Count);
        for (int i = 0; i < _surroundingsRoads.Count; i++)
        {
            var (mesh, slice) = _surroundingsRoads[i];
            if (!TryMap(mesh.Texture, out int tex) ||
                !TryMapOptional(mesh.NearTexture, out int? nearTex) ||
                !TryMapOptional(mesh.FarTexture, out int? farTex))
            {
                return false;
            }

            LotScene.Mesh mappedMesh = tex == mesh.Texture && nearTex == mesh.NearTexture && farTex == mesh.FarTexture
                ? mesh
                : mesh with { Texture = tex, NearTexture = nearTex, FarTexture = farTex };
            remappedRoads.Add((mappedMesh, slice));
        }

        remappedDecorations = new List<LotScene.Sprite>(_surroundingsDecorations.Count);
        for (int i = 0; i < _surroundingsDecorations.Count; i++)
        {
            LotScene.Sprite sp = _surroundingsDecorations[i];
            if (!TryMap(sp.Texture, out int tex) ||
                !TryMapOptional(sp.DepthTexture, out int? depthTex) ||
                !TryMapZoom(sp.Near, out LotScene.ZoomImage? near) ||
                !TryMapZoom(sp.Far, out LotScene.ZoomImage? far) ||
                !TryMapZoom(sp.FloorShadow, out LotScene.ZoomImage? shadow) ||
                !TryMapZoom(sp.FloorShadowNear, out LotScene.ZoomImage? shadowNear) ||
                !TryMapZoom(sp.FloorShadowFar, out LotScene.ZoomImage? shadowFar))
            {
                return false;
            }

            LotScene.Sprite mappedSprite =
                tex == sp.Texture &&
                depthTex == sp.DepthTexture &&
                ReferenceEquals(near, sp.Near) &&
                ReferenceEquals(far, sp.Far) &&
                ReferenceEquals(shadow, sp.FloorShadow) &&
                ReferenceEquals(shadowNear, sp.FloorShadowNear) &&
                ReferenceEquals(shadowFar, sp.FloorShadowFar)
                    ? sp
                    : sp with
                    {
                        Texture = tex,
                        DepthTexture = depthTex,
                        Near = near,
                        Far = far,
                        FloorShadow = shadow,
                        FloorShadowNear = shadowNear,
                        FloorShadowFar = shadowFar,
                    };
            remappedDecorations.Add(mappedSprite);
        }

        return true;
    }

    private void Install(PreparedScene loaded, string path, long revision)
    {
        int textureCount = loaded.Scene.Textures.Count;
        var textures = new GPUTexture?[textureCount];
        var uploads = new List<(int Index, (int Width, int Height, bool Depth8, byte[] Pixels) Image, bool Mipmapped, GPUContext.SharedTextureKey Key)>();
        List<string> keys = new(textureCount);
        string rootDir = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";

        var previousCachedByKey = _cachedTextures;
        var previousMasksByKey = _cachedMasks;
        var previousTextures = new HashSet<GPUTexture>(ReferenceEqualityComparer.Instance);
        foreach (GPUTexture oldTex in _sceneTextures) previousTextures.Add(oldTex);
        foreach (GPUTexture oldTex in _cachedTextures.Values) previousTextures.Add(oldTex);
        foreach (var lruEntry in _lotTextureLru.Values) previousTextures.Add(lruEntry.Texture);

        var batchDedup = new Dictionary<GPUContext.SharedTextureKey, GPUTexture>();

        for (int index = 0; index < textureCount; index++)
        {
            LotScene.Texture image = loaded.Scene.Textures[index];
            string key = CacheTexturePath(rootDir, image.File);
            keys.Add(key);
            var format = string.Equals(image.Encoding, "depth8", StringComparison.Ordinal)
                ? SDL_GPU_TEXTUREFORMAT_R8_UNORM
                : GPUContext.ColorFormat;
            bool wantsMip = !string.Equals(image.Encoding, "depth8", StringComparison.Ordinal)
                && (image.Width > 1 || image.Height > 1);
            GPUTexture? cached = _cachedTextures.GetValueOrDefault(key)
                ?? _dynamicTextureCache.GetValueOrDefault(key)
                ?? (_lotTextureLru.TryGetValue(key, out var lruHit) ? lruHit.Texture : null);
            if (cached is not null && cached.Handle != nint.Zero && cached.Width == image.Width && cached.Height == image.Height && cached.Format == format
                && (!wantsMip || cached.NumLevels > 1))
            {
                textures[index] = cached;
            }
            else
            {
                GPUContext.SharedTextureKey uploadKey;
                (int Width, int Height, bool Depth8, byte[] Pixels) preparedImage = default;
                bool hasPrepared = loaded.PreparedUploads.TryGetValue(index, out preparedImage);
                if (loaded.UploadKeys.TryGetValue(index, out var preKey))
                {
                    uploadKey = preKey;
                }
                else
                {
                    if (!hasPrepared)
                    {
                        byte[] raw = LotScene.ReadPixels([image], ResolveRealPath(rootDir))[0];
                        if (!loaded.DeferredMasks && index < loaded.Masks.Length)
                            loaded.Masks[index] = PickerAlphaMask.FromTexture(image, raw);
                        preparedImage = PrepareUpload(image, raw);
                        hasPrepared = true;
                    }
                    uploadKey = GPUContext.ComputeContentKey(preparedImage.Width, preparedImage.Height, preparedImage.Depth8, wantsMip, preparedImage.Pixels);
                }

                if (batchDedup.TryGetValue(uploadKey, out var sameLotTex))
                {
                    textures[index] = sameLotTex;
                }
                else if (GPU.TryAcquireSharedTexture(uploadKey) is { } sharedTex)
                {
                    if (previousTextures.Contains(sharedTex))
                        sharedTex.Dispose();
                    batchDedup[uploadKey] = sharedTex;
                    textures[index] = sharedTex;
                }
                else
                {
                    if (!hasPrepared)
                    {
                        byte[] raw = LotScene.ReadPixels([image], ResolveRealPath(rootDir))[0];
                        if (!loaded.DeferredMasks && index < loaded.Masks.Length)
                            loaded.Masks[index] = PickerAlphaMask.FromTexture(image, raw);
                        preparedImage = PrepareUpload(image, raw);
                    }
                    uploads.Add((index, preparedImage, wantsMip, uploadKey));
                }
            }
        }

        if (uploads.Count > 0)
        {
            var uniqueUploads = new List<(int FirstIndex, (int Width, int Height, bool Depth8, byte[] Pixels) Image, bool Mipmapped, GPUContext.SharedTextureKey Key, List<int> Indices)>(uploads.Count);
            var pendingByKey = new Dictionary<GPUContext.SharedTextureKey, int>(uploads.Count);
            for (int i = 0; i < uploads.Count; i++)
            {
                var u = uploads[i];
                if (pendingByKey.TryGetValue(u.Key, out int slotIdx))
                {
                    uniqueUploads[slotIdx].Indices.Add(u.Index);
                }
                else
                {
                    pendingByKey[u.Key] = uniqueUploads.Count;
                    uniqueUploads.Add((u.Index, u.Image, u.Mipmapped, u.Key, [u.Index]));
                }
            }

            var batch = new (int Width, int Height, bool Depth8, byte[] Pixels)[uniqueUploads.Count];
            var batchMips = new bool[uniqueUploads.Count];
            for (int i = 0; i < uniqueUploads.Count; i++)
            {
                batch[i] = uniqueUploads[i].Image;
                batchMips[i] = uniqueUploads[i].Mipmapped;
            }

            IReadOnlyList<GPUTexture> uploaded = GPU.UploadTextures(batch, batchMips);
            for (int i = 0; i < uploaded.Count; i++)
            {
                GPUTexture tex = uploaded[i];
                GPU.RegisterSharedTexture(uniqueUploads[i].Key, tex);
                foreach (int dstIdx in uniqueUploads[i].Indices)
                    textures[dstIdx] = tex;
            }
        }

        List<GPUTexture> resolved = new(textureCount);
        for (int i = 0; i < textureCount; i++)
        {
            resolved.Add(textures[i]!);
        }

        if (Scene is null || loaded.Scene.Camera != Scene.Camera || loaded.Scene.SelectedLevel != Scene.SelectedLevel)
        {
            WallPaintPreview = null;
            _wallPaintPixels = null;
            RetireDistinctTextures(_wallPaintTextures);
            _wallPaintTextures = [];
            _wallPaintTextureKeys = [];
            _wallPaintByWall.Clear();
        }

        LotScene? previousScene = Scene;
        LotScene? previousInstalledScene = _installedScene ?? previousScene;
        Scene = loaded.Scene;
        _installedScene = loaded.Scene;
        _pooledVertexFrames.Clear();
        if (previousScene is not null &&
                 previousScene.House == loaded.Scene.House &&
                 previousScene.Camera != loaded.Scene.Camera &&
                 previousScene.LotWidth is int prevW && previousScene.LotHeight is int prevH &&
                 previousScene.OriginX is float prevOx && previousScene.OriginY is float prevOy &&
                 loaded.Scene.LotWidth is int nextW && loaded.Scene.LotHeight is int nextH &&
                 loaded.Scene.OriginX is float nextOx && loaded.Scene.OriginY is float nextOy)
        {
            float scale = MathF.Max(UIScale, 0.01f) * _visualZoomFactor;
            if (scale > 0f)
            {
                Vector2 prevSize = new(prevW, prevH);
                Vector2 nextSize = new(nextW, nextH);
                Vector2 prevCentre = new Vector2(previousScene.Width, previousScene.Height) * 0.5f;
                Vector2 prevProjected = prevCentre - _pan / scale + new Vector2(prevOx, prevOy) - new Vector2(34f, 158f);
                Vector2 prevCamPt = new(prevProjected.Y / 32f + prevProjected.X / 64f, prevProjected.Y / 32f - prevProjected.X / 64f);
                Vector2 lotPt = previousScene.Camera.LotPoint(prevCamPt, prevSize);
                Vector2 nextCentre = new Vector2(loaded.Scene.Width, loaded.Scene.Height) * 0.5f;
                Vector2 newPan = (nextCentre - (loaded.Scene.Camera.ProjectedPoint(lotPt, nextSize) - new Vector2(nextOx, nextOy))) * scale;
                _pan = SimsSDL.Core.SceneViewport.ClampedPan(newPan, loaded.Scene, scale);
            }
        }
        _sceneMasks = loaded.DeferredMasks ? [] : [.. loaded.Masks];
        _deferredPixelTextures = loaded.DeferredMasks ? [.. loaded.Scene.Textures] : [];
        SceneRoot = rootDir;
        _sceneRevision = revision;
        _animationSequence = 0;
        _dynamicMeshHashes.Clear();
        _lastPluginSceneRevision = -1;

        var fileMap = new Dictionary<string, int>(textureCount);
        for (int index = 0; index < textureCount; index++)
        {
            fileMap[loaded.Scene.Textures[index].File] = index;
        }

        _preparedSurroundings = null;
        if (_surroundingsMargin > 0
            && _terrainBuffer is not null
            && previousScene is not null
            && previousInstalledScene is not null
            && CanReuseSurroundings(previousInstalledScene, loaded.Scene)
            && !MissingStreets(loaded.Scene)
            && TryRemapSurroundingsTextures(previousScene, fileMap, out var remappedRoads, out var remappedDecorations))
        {
            if (!ReadOnlyListSequenceEqual(previousScene.TerrainVertices, loaded.Scene.TerrainVertices))
            {
                Retire(_terrainBuffer);
                _terrainBuffer = MakeTerrain(loaded.Scene, skipOuterSkirtRing: _surroundingsTerrain is not null);
            }
            IReadOnlyList<LotScene.Sprite> oldDecorations = _surroundingsDecorations;
            _surroundingsRoads = remappedRoads;
            _surroundingsDecorations = remappedDecorations;
            if (ReferenceEquals(_sceneryProjDecorations, oldDecorations))
                _sceneryProjDecorations = remappedDecorations;
            if (ReferenceEquals(_sceneryShadowDecorations, oldDecorations))
                _sceneryShadowDecorations = remappedDecorations;
        }
        else
        {
            Retire(_terrainBuffer);
            _terrainBuffer = MakeTerrain(loaded.Scene);
            Retire(_surroundingsTerrain);
            _surroundingsTerrain = null;
            Retire(_surroundingsRoadBuffer);
            _surroundingsRoadBuffer = null;
            Retire(_surroundingsSurfaceMask);
            _surroundingsSurfaceMask = null;
            _surroundingsRoads = [];
            _surroundingsDecorations = [];
            _surroundingsScenery = [];
            _surroundingsMargin = 0;
            _surroundingsGeneration++;
            _preparedSurroundings = loaded.Surroundings;
        }

        _buildGridDirty = true;

        IReadOnlyList<LotScene.Mesh> allMeshes = loaded.Scene.Meshes ?? [];
        List<LotScene.Sprite> keptSprites = new(loaded.Scene.Sprites.Count);
        foreach (LotScene.Sprite sprite in loaded.Scene.Sprites)
        {
            if ((sprite.ObjectID ?? 0) == 0)
            {
                keptSprites.Add(sprite);
            }
        }

        List<LotScene.Mesh> keptMeshes = new(allMeshes.Count);
        List<int> staticAllIndices = new(allMeshes.Count);
        List<LotScene.Mesh> dynamicMeshesInitial = [];
        List<int> dynamicAllIndices = [];
        // Fix Lot Streets: the lot's own street tiles the town's street is drawn over (see LotSurroundings).
        if (loaded.Surroundings is { } freshSurroundings)
            _hiddenLotFloors = freshSurroundings.Value.HiddenLotFloors;
        else if (previousScene is null || previousScene.House != loaded.Scene.House || _surroundingsMargin <= 0)
            _hiddenLotFloors = s_noHiddenFloors;
        int hiddenFloorCount = 0;
        for (int allIdx = 0; allIdx < allMeshes.Count; allIdx++)
        {
            LotScene.Mesh mesh = allMeshes[allIdx];
            if (mesh.ObjectID == 0 && mesh.Floor is { } hiddenFloor && (mesh.Level ?? 1) == 1 &&
                _hiddenLotFloors.Contains((hiddenFloor.X, hiddenFloor.Y)))
            {
                hiddenFloorCount++;
                continue;
            }
            if (mesh.ObjectID == 0)
            {
                keptMeshes.Add(mesh);
                staticAllIndices.Add(allIdx);
            }
            else
            {
                dynamicMeshesInitial.Add(mesh);
                dynamicAllIndices.Add(allIdx);
            }
        }

        _staticSprites = keptSprites;
        _staticMeshes = keptMeshes;
        _staticSpriteCount = keptSprites.Count;
        _staticMeshCount = keptMeshes.Count;
        _staticMeshBounds = hiddenFloorCount > 0 ? ScenePicker.ComputeMeshBounds(keptMeshes) : loaded.StaticMeshBounds;

        HasElevatedOrBuildingContent = HasElevatedOrBuilding(allMeshes, loaded.Scene.Sprites);
        bool hasStaticRenderableMesh = false;
        foreach (LotScene.Mesh mesh in keptMeshes)
        {
            if (!(mesh.Floor is { } floor && (mesh.Level ?? 1) == 1 && floor.Pattern is 9 or 10 or 11 or 65534))
            {
                hasStaticRenderableMesh = true;
                break;
            }
        }
        _hasStaticRenderableMesh = hasStaticRenderableMesh;
        HasRenderableOverlayContent = hasStaticRenderableMesh ||
                                      keptSprites.Count > 0 ||
                                      dynamicMeshesInitial.Count > 0 ||
                                      loaded.Scene.Sprites.Count > keptSprites.Count;

        _staticShadowSpriteIndices = StaticShadowSpriteIndices(keptSprites);

        _activeShadowSpriteIndices.Clear();
        for (int index = 0; index < loaded.Scene.Sprites.Count; index++)
        {
            if (HasFloorShadow(loaded.Scene.Sprites[index]))
            {
                _activeShadowSpriteIndices.Add(index);
            }
        }

        List<OrderedDrawEntry> cachedStaticEntries = StaticDrawEntries(keptSprites, keptMeshes);
        _staticDrawEntries = cachedStaticEntries;

        List<int> staticMeshOrder = [];
        foreach (OrderedDrawEntry entry in cachedStaticEntries)
        {
            if (entry.IsMesh)
            {
                staticMeshOrder.Add(entry.Index);
            }
        }

        RetireDistinctBuffers(_meshSlices);
        List<MeshSlice?> builtStaticSlices = MakeCombinedMeshes(keptMeshes, staticMeshOrder, out (MeshSlice, int)? builtFloorDepth);
        List<MeshSlice?> builtDynamicSlices = dynamicMeshesInitial.Count == 0 ? [] : MakeCombinedMeshes(dynamicMeshesInitial, null, out _);
        _staticMeshSlices = builtStaticSlices;
        _floorDepth = builtFloorDepth;

        List<MeshSlice?> initialSlices = Enumerable.Repeat<MeshSlice?>(null, allMeshes.Count).ToList();
        for (int staticIdx = 0; staticIdx < staticAllIndices.Count; staticIdx++)
        {
            initialSlices[staticAllIndices[staticIdx]] = builtStaticSlices[staticIdx];
        }

        for (int dynIdx = 0; dynIdx < dynamicAllIndices.Count; dynIdx++)
        {
            initialSlices[dynamicAllIndices[dynIdx]] = builtDynamicSlices[dynIdx];
        }

        _meshSlices = initialSlices;
        _meshBounds = loaded.AllMeshBounds;

        _drawItems = loaded.DrawItems;
        SplitBuriedItems(loaded.Scene);
        _picker = null;
        _pickerDirty = true;
        _cachedObjectHit = null;
        _cachedWallHit = null;
        _groundPicker = loaded.GroundPicker;
        _sceneTextures = resolved;
        BaseTextureCount = resolved.Count;
        _textureIndexByFile = fileMap;
        UpdateSceneEnvironmentMaps(loaded.Scene);
        _uploadedVoxelPixels = loaded.Scene.VoxelMap?.Pixels;
        List<int> staticDynShadowIndices = [];
        List<int> allInitialDynShadowIndices = [];
        int staticCheckIdx = 0;
        for (int sIdx = 0; sIdx < loaded.Scene.Sprites.Count; sIdx++)
        {
            LotScene.Sprite sprite = loaded.Scene.Sprites[sIdx];
            bool isStaticSprite = (sprite.ObjectID ?? 0) == 0;
            if (sprite.DynamicShadow == true && sprite.DepthTexture is not null)
            {
                allInitialDynShadowIndices.Add(sIdx);
                if (isStaticSprite)
                    staticDynShadowIndices.Add(staticCheckIdx);
            }
            if (isStaticSprite)
                staticCheckIdx++;
        }
        _staticDynamicShadowSpriteIndices = [.. staticDynShadowIndices];
        _dynamicShadowSpriteIndices = allInitialDynShadowIndices;
        _hasDynamicShadowSprites = allInitialDynShadowIndices.Count > 0;

        var nextCachedTextures = new Dictionary<string, GPUTexture>(keys.Count);
        var nextCachedMasks = new Dictionary<string, PickerAlphaMask>(loaded.DeferredMasks ? 0 : keys.Count);
        for (int i = 0; i < keys.Count; i++)
        {
            nextCachedTextures[keys[i]] = resolved[i];
            if (!loaded.DeferredMasks)
                nextCachedMasks[keys[i]] = loaded.Masks[i];
        }

        _cachedTextures = nextCachedTextures;
        _cachedMasks = nextCachedMasks;

        bool sameHouse = previousScene is not null && previousScene.House == loaded.Scene.House;
        var activeKept = new HashSet<GPUTexture>(ReferenceEqualityComparer.Instance);
        foreach (GPUTexture keep in resolved) activeKept.Add(keep);
        foreach (GPUTexture keep in nextCachedTextures.Values) activeKept.Add(keep);
        foreach (GPUTexture keep in _dynamicTextureCache.Values) activeKept.Add(keep);

        if (sameHouse)
        {
            foreach (string activeKey in nextCachedTextures.Keys)
            {
                if (_lotTextureLru.ContainsKey(activeKey))
                    RemoveFromLotTextureLru(activeKey, retire: false);
            }
            foreach (var (oldKey, oldTex) in previousCachedByKey)
            {
                if (!nextCachedTextures.ContainsKey(oldKey) && !activeKept.Contains(oldTex))
                {
                    PickerAlphaMask? oldMask = previousMasksByKey.TryGetValue(oldKey, out var m) ? m : null;
                    AddToLotTextureLru(oldKey, oldTex, oldMask);
                }
            }
            TrimLotTextureLru(activeKept);
        }
        else
        {
            ClearLotTextureLru(activeKept);
        }

        if (previousTextures.Count > 0)
        {
            foreach (GPUTexture keep in activeKept) previousTextures.Remove(keep);
            foreach (var lruEntry in _lotTextureLru.Values) previousTextures.Remove(lruEntry.Texture);
            foreach (GPUTexture dead in previousTextures) Retire(dead);
        }

        if (_pendingFrames.Count > 0)
        {
            ApplyPendingAnimation();
        }
    }

    internal bool TryApplyCutawayDelta(string path, long baseRevision, long revision)
    {
        if (Scene is not { } previousScene || SceneRoot is null || _sceneRevision != baseRevision || _sceneLoadsInFlight > 0 ||
            !SimsSimulation.InMemorySessionAssets.TryGetPayload<SimsSimulation.SceneExporter.ExportedLotScene>(path, out var exported) ||
            exported?.Delta is not { } delta || delta.BaseRevision != baseRevision ||
            delta.TextureStart != BaseTextureCount || delta.TextureStart > _sceneTextures.Count ||
            delta.StaticStart + delta.RemoveCount > _staticSprites.Count)
        {
            return false;
        }

        GPU.BatchingUploads(() => ApplyCutawayDelta(previousScene, delta, revision));
        return true;
    }

    private void ApplyCutawayDelta(LotScene previousScene, SimsSimulation.SceneExporter.CutawaySceneDelta delta, long revision)
    {
        LotScene.Texture[] appended = LotScene.ToTextures(delta.Textures);
        var (resolvedNew, resolvedMasks) = ResolveAppendedTextures(appended, previousScene);

        var textures = new List<LotScene.Texture>(delta.TextureStart + appended.Length);
        for (int i = 0; i < delta.TextureStart; i++)
            textures.Add(previousScene.Textures[i]);
        textures.AddRange(appended);

        _sceneTextures.RemoveRange(delta.TextureStart, _sceneTextures.Count - delta.TextureStart);
        if (_sceneMasks.Count > delta.TextureStart)
            _sceneMasks.RemoveRange(delta.TextureStart, _sceneMasks.Count - delta.TextureStart);
        _deferredPixelTextures.Clear();
        bool anyMissingMask = false;
        for (int offset = 0; offset < appended.Length; offset++)
        {
            LotScene.Texture image = appended[offset];
            int index = _sceneTextures.Count;
            GPUTexture texture = resolvedNew[offset]!;
            _sceneTextures.Add(texture);
            _textureIndexByFile[image.File] = index;
            if (!anyMissingMask && _sceneMasks.Count == index)
                _sceneMasks.Add(resolvedMasks[offset]);
            else
                anyMissingMask = true;
            string key = CacheTexturePath(SceneRoot!, image.File);
            _cachedTextures[key] = texture;
            _cachedMasks[key] = resolvedMasks[offset];
        }
        if (anyMissingMask)
            _deferredPixelTextures = [.. textures];
        BaseTextureCount = _sceneTextures.Count;

        LotScene.Sprite[] walls = LotScene.ToSprites(delta.Sprites);
        var staticSprites = new List<LotScene.Sprite>(_staticSprites.Count - delta.RemoveCount + walls.Length);
        staticSprites.AddRange(_staticSprites.GetRange(0, delta.StaticStart));
        staticSprites.AddRange(walls);
        int tail = delta.StaticStart + delta.RemoveCount;
        staticSprites.AddRange(_staticSprites.GetRange(tail, _staticSprites.Count - tail));

        var sprites = new List<LotScene.Sprite>(staticSprites.Count + previousScene.Sprites.Count - _staticSpriteCount);
        sprites.AddRange(staticSprites);
        foreach (LotScene.Sprite sprite in previousScene.Sprites)
        {
            if ((sprite.ObjectID ?? 0) != 0)
                sprites.Add(sprite);
        }

        LotScene scene = previousScene with { Textures = textures, Sprites = sprites };
        Scene = scene;
        _sceneRevision = revision;
        _newestRequestedRevision = Math.Max(_newestRequestedRevision, revision);
        _animationSequence = 0;
        _lastPluginSceneRevision = -1;
        _buildGridDirty = true;

        _staticSprites = staticSprites;
        _staticSpriteCount = staticSprites.Count;
        _staticShadowSpriteIndices = StaticShadowSpriteIndices(staticSprites);
        _staticDrawEntries = StaticDrawEntries(staticSprites, _staticMeshes);

        _activeShadowSpriteIndices.Clear();
        List<int> staticDynShadowIndices = [];
        List<int> allDynShadowIndices = [];
        for (int index = 0; index < sprites.Count; index++)
        {
            LotScene.Sprite sprite = sprites[index];
            if (HasFloorShadow(sprite))
                _activeShadowSpriteIndices.Add(index);
            if (sprite.DynamicShadow == true && sprite.DepthTexture is not null)
            {
                allDynShadowIndices.Add(index);
                if (index < staticSprites.Count)
                    staticDynShadowIndices.Add(index);
            }
        }
        _staticDynamicShadowSpriteIndices = [.. staticDynShadowIndices];
        _dynamicShadowSpriteIndices = allDynShadowIndices;
        _hasDynamicShadowSprites = allDynShadowIndices.Count > 0;

        IReadOnlyList<LotScene.Mesh> meshes = scene.Meshes ?? [];
        HasElevatedOrBuildingContent = HasElevatedOrBuilding(meshes, sprites);
        HasRenderableOverlayContent = _hasStaticRenderableMesh || sprites.Count > 0 || meshes.Count > _staticMeshCount;

        _drawItems = SceneDrawItem.Ordered(scene);
        SplitBuriedItems(scene);
        _picker = null;
        _pickerDirty = true;
        _cachedObjectHit = null;
        _cachedWallHit = null;

        if (_pendingFrames.Count > 0)
        {
            ApplyPendingAnimation();
        }
    }

    private static int[] StaticShadowSpriteIndices(List<LotScene.Sprite> staticSprites)
    {
        List<int> indices = [];
        for (int index = 0; index < staticSprites.Count; index++)
        {
            if (HasFloorShadow(staticSprites[index]))
            {
                indices.Add(index);
            }
        }
        return [.. indices];
    }

    private static List<OrderedDrawEntry> StaticDrawEntries(List<LotScene.Sprite> staticSprites, List<LotScene.Mesh> staticMeshes)
    {
        List<OrderedDrawEntry> entries = new(staticSprites.Count + staticMeshes.Count);
        for (int index = 0; index < staticSprites.Count; index++)
        {
            LotScene.Sprite sprite = staticSprites[index];
            entries.Add(new OrderedDrawEntry(
                sprite.Level ?? 1,
                sprite.Layer ?? 0,
                sprite.Depth ?? index,
                false,
                index,
                SceneDrawItem.Sprite(index)));
        }

        for (int index = 0; index < staticMeshes.Count; index++)
        {
            LotScene.Mesh mesh = staticMeshes[index];
            entries.Add(new OrderedDrawEntry(
                mesh.Level ?? 1,
                mesh.Layer ?? 1,
                mesh.Depth,
                true,
                index,
                SceneDrawItem.Mesh(index)));
        }

        int spriteCount = staticSprites.Count;
        entries.Sort((a, b) => OrderedDrawEntry.Compare(in a, in b, spriteCount));
        return entries;
    }

    private static bool HasElevatedOrBuilding(IReadOnlyList<LotScene.Mesh> meshes, IReadOnlyList<LotScene.Sprite> sprites)
    {
        foreach (LotScene.Mesh mesh in meshes)
        {
            if (mesh.Roof is not null || mesh.Floor is null)
            {
                return true;
            }
        }

        foreach (LotScene.Sprite sprite in sprites)
        {
            if (sprite.Wall is not null || sprite.Junction is not null || sprite.ArchitectureDepth is not null ||
                ((sprite.ObjectID ?? 0) != 0 && MathF.Max(sprite.Width, sprite.Height) >= 44f))
            {
                return true;
            }
        }

        return false;
    }

    internal bool HasPendingFrames => _pendingFrames.Count > 0;
    internal bool HasElevatedOrBuildingContent { get; private set; }
    internal bool HasRenderableOverlayContent { get; private set; }
    private bool _hasStaticRenderableMesh;

    internal Action? AnimationFramesTaken { get; set; }

    public void QueueAnimation(SceneAnimation frame)
    {
        if (frame.BaseRevision < _sceneRevision)
        {
            return;
        }

        for (int i = _pendingFrames.Count - 1; i >= 0; i--)
        {
            SceneAnimation pending = _pendingFrames[i];
            if (pending.BaseRevision == frame.BaseRevision)
            {
                _pendingFrames[i] = CarryVoxelMap(frame, pending);
                return;
            }
        }

        if (_pendingFrames.Count >= MaxPendingAnimationRevisions)
        {
            _pendingFrames.RemoveAt(0);
        }
        _pendingFrames.Add(frame);
    }

    private const int MaxPendingAnimationRevisions = 4;

    private static SceneAnimation CarryVoxelMap(SceneAnimation frame, SceneAnimation earlier) =>
        !frame.HasDirectVoxelMapState && frame.VoxelMap is null && !frame.VoxelMapCleared
            && (earlier.VoxelMap is not null || earlier.VoxelMapCleared)
            ? frame with { VoxelMap = earlier.VoxelMap, VoxelMapCleared = earlier.VoxelMapCleared }
            : frame;

    public void ApplyPendingAnimation(nint command = 0)
    {
        AnimationFramesTaken?.Invoke();
        if (_pendingFrames.Count == 0)
        {
            return;
        }

        SceneAnimation? targetFrame = null;
        int kept = 0;
        for (int i = 0; i < _pendingFrames.Count; i++)
        {
            SceneAnimation frame = _pendingFrames[i];
            if (frame.BaseRevision == _sceneRevision)
            {
                targetFrame = frame;
            }
            else if (frame.BaseRevision > _sceneRevision)
            {
                _pendingFrames[kept++] = frame;
            }
        }

        _pendingFrames.RemoveRange(kept, _pendingFrames.Count - kept);
        if (targetFrame is null)
        {
            return;
        }
        _worldShadowAnimSeq++;

        GPU.BatchingUploads(command, () =>
        {
            ApplyAnimation(targetFrame);
        });
    }

    private (GPUTexture?[] Resolved, PickerAlphaMask[] Masks) ResolveAppendedTextures(IReadOnlyList<LotScene.Texture> images, LotScene previousScene)
    {
        var resolvedNew = images.Count > 0 ? new GPUTexture?[images.Count] : [];
        var resolvedMasks = images.Count > 0 ? new PickerAlphaMask[images.Count] : [];

        if (images.Count > 0)
        {
            int count = images.Count;
            List<int> missingIndices = [];
            List<LotScene.Texture> missingTextures = [];
            List<string> missingKeys = [];
            List<bool> missingMips = [];
            const bool deferMasks = false;

            for (int offset = 0; offset < count; offset++)
            {
                LotScene.Texture image = images[offset];
                var format = string.Equals(image.Encoding, "depth8", StringComparison.Ordinal)
                    ? SDL_GPU_TEXTUREFORMAT_R8_UNORM
                    : GPUContext.ColorFormat;
                bool wantsMip = !string.Equals(image.Encoding, "depth8", StringComparison.Ordinal)
                    && (image.Width > 1 || image.Height > 1);

                if (_textureIndexByFile.TryGetValue(image.File, out int existingIndex)
                    && (uint)existingIndex < (uint)_sceneTextures.Count
                    && (uint)existingIndex < (uint)previousScene.Textures.Count
                    && string.Equals(previousScene.Textures[existingIndex].File, image.File, StringComparison.Ordinal))
                {
                    GPUTexture existing = _sceneTextures[existingIndex];
                    if (existing.Handle != nint.Zero && existing.Width == image.Width && existing.Height == image.Height && existing.Format == format
                        && (!wantsMip || existing.NumLevels > 1))
                    {
                        resolvedNew[offset] = existing;
                        if (!deferMasks && (uint)existingIndex < (uint)_sceneMasks.Count)
                        {
                            resolvedMasks[offset] = _sceneMasks[existingIndex];
                        }

                        continue;
                    }
                }

                string key = AnimationTexturePath(SceneRoot!, image.File);
                GPUTexture? cached = _cachedTextures.GetValueOrDefault(key) ?? _dynamicTextureCache.GetValueOrDefault(key);
                PickerAlphaMask? mask = deferMasks
                    ? default
                    : _cachedMasks.TryGetValue(key, out var cachedMask)
                        ? cachedMask
                        : _dynamicMaskCache.TryGetValue(key, out var dynMask)
                            ? dynMask
                            : null;
                if (cached is not null && cached.Handle != nint.Zero && cached.Width == image.Width && cached.Height == image.Height && cached.Format == format
                    && (deferMasks || mask is { }) && (!wantsMip || cached.NumLevels > 1))
                {
                    resolvedNew[offset] = cached;
                    if (!deferMasks)
                        resolvedMasks[offset] = mask!.Value;
                }
                else
                {
                    missingIndices.Add(offset);
                    missingTextures.Add(image);
                    missingKeys.Add(key);
                    missingMips.Add(wantsMip);
                }
            }

            if (missingTextures.Count > 0)
            {
                string standardizedRoot = ResolveRealPath(SceneRoot!);
                List<byte[]> rawData = LotScene.ReadPixels(missingTextures, standardizedRoot);
                var uploadBatch = new List<(int Width, int Height, bool Depth8, byte[] Pixels)>(missingTextures.Count);
                var uploadBatchMips = new List<bool>(missingTextures.Count);
                var uploadBatchKeys = new List<GPUContext.SharedTextureKey>(missingTextures.Count);
                var uploadTargets = new List<List<int>>(missingTextures.Count);
                var pendingKeySlot = new Dictionary<GPUContext.SharedTextureKey, int>(missingTextures.Count);
                var localOwned = new HashSet<GPUTexture>(ReferenceEqualityComparer.Instance);
                foreach (GPUTexture t in _sceneTextures) localOwned.Add(t);
                foreach (GPUTexture t in _cachedTextures.Values) localOwned.Add(t);
                foreach (GPUTexture t in _dynamicTextureCache.Values) localOwned.Add(t);

                for (int i = 0; i < missingTextures.Count; i++)
                {
                    int targetOffset = missingIndices[i];
                    if (!deferMasks)
                        resolvedMasks[targetOffset] = PickerAlphaMask.FromTexture(missingTextures[i], rawData[i]);
                    var prep = PrepareUpload(missingTextures[i], rawData[i]);
                    bool wantsMip = missingMips[i];
                    var contentKey = GPUContext.ComputeContentKey(prep.Width, prep.Height, prep.Depth8, wantsMip, prep.Pixels);
                    if (pendingKeySlot.TryGetValue(contentKey, out int slot))
                    {
                        uploadTargets[slot].Add(targetOffset);
                    }
                    else if (GPU.TryAcquireSharedTexture(contentKey) is { } sharedTex)
                    {
                        if (localOwned.Contains(sharedTex))
                            sharedTex.Dispose();
                        else
                            localOwned.Add(sharedTex);
                        resolvedNew[targetOffset] = sharedTex;
                    }
                    else
                    {
                        pendingKeySlot[contentKey] = uploadBatch.Count;
                        uploadBatch.Add(prep);
                        uploadBatchMips.Add(wantsMip);
                        uploadBatchKeys.Add(contentKey);
                        uploadTargets.Add([targetOffset]);
                    }
                }

                if (uploadBatch.Count > 0)
                {
                    IReadOnlyList<GPUTexture> uploaded = GPU.UploadTextures(uploadBatch, CollectionsMarshal.AsSpan(uploadBatchMips));
                    for (int i = 0; i < uploaded.Count; i++)
                    {
                        GPUTexture tex = uploaded[i];
                        GPU.RegisterSharedTexture(uploadBatchKeys[i], tex);
                        foreach (int dstOffset in uploadTargets[i])
                            resolvedNew[dstOffset] = tex;
                    }
                }
            }
        }

        return (resolvedNew, resolvedMasks);
    }

    public void ApplyAnimation(SceneAnimation frame)
    {
        if (Scene is null || SceneRoot is null)
        {
            throw new ContentError("Animation requires a scene snapshot");
        }

        LotScene previousScene = Scene;
        // Open neighbor lots drawn in the scene keep their textures after the lot's own: the frame's new ones move
        // past them.
        if (previousScene.AttachedTextureCount is > 0 and var attached)
            frame = frame.WithAttachedTextures(BaseTextureCount - attached, attached);
        if (previousScene.AttachedNeighbors is { Count: > 0 } && AnimationMerger is { } animationMerger)
            frame = animationMerger(previousScene, frame);
        int keepCount = frame.TextureStart;
        if (keepCount < 0 || keepCount > _sceneTextures.Count || (BaseTextureCount > 0 && keepCount != BaseTextureCount))
        {
            throw new ContentError($"Animation TextureStart ({keepCount}) is out of range for scene texture count ({_sceneTextures.Count}) / base ({BaseTextureCount})");
        }

        LotScene updated = frame.Applying(previousScene, _staticSprites, _staticMeshes, _sceneRevision, _animationSequence);
        ulong staticShadowSpriteHash = ComputeDynamicSpriteHash(frame.Sprites, updated.Textures, staticShadowOnly: true);
        if (staticShadowSpriteHash != _lastStaticShadowSpriteHash)
        {
            _lastStaticShadowSpriteHash = staticShadowSpriteHash;
            _worldStaticShadowSpriteSeq++;
        }
        ulong dynamicSpriteHash = ComputeDynamicSpriteHash(frame.Sprites, updated.Textures, staticShadowOnly: false);
        if (dynamicSpriteHash != _lastDynamicSpriteHash)
        {
            _lastDynamicSpriteHash = dynamicSpriteHash;
            _worldShadowSpriteSeq++;
        }

        var (resolvedNew, resolvedMasks) = ResolveAppendedTextures(frame.Textures, previousScene);

        IReadOnlyList<LotScene.Mesh> allUpdatedMeshes = updated.Meshes ?? [];
        List<LotScene.Mesh> dynamicMeshes = _dynamicMeshesScratch;
        dynamicMeshes.Clear();
        if (allUpdatedMeshes.Count > _staticMeshCount)
        {
            int dynCount = allUpdatedMeshes.Count - _staticMeshCount;
            if (dynamicMeshes.Capacity < dynCount)
                dynamicMeshes.Capacity = dynCount;
            for (int m = _staticMeshCount; m < allUpdatedMeshes.Count; m++)
            {
                dynamicMeshes.Add(allUpdatedMeshes[m]);
            }
        }

        List<MeshSlice?> dynamicSlices = _dynamicSlicesScratch;
        dynamicSlices.Clear();
        _dynamicMeshHashesScratch.Clear();
        if (dynamicMeshes.Count > 0)
        {
            MakeCombinedDynamicMeshes(dynamicMeshes, dynamicSlices);
        }

        Vector4[] nextBounds;
        if (dynamicMeshes.Count == 0)
        {
            nextBounds = _staticMeshBounds;
        }
        else
        {
            int totalMeshCount = _staticMeshBounds.Length + dynamicMeshes.Count;
            bool useFirst = !ReferenceEquals(_meshBounds, _animationMeshBounds[0]);
            nextBounds = _animationMeshBounds[useFirst ? 0 : 1];
            if (nextBounds.Length != totalMeshCount)
            {
                nextBounds = new Vector4[totalMeshCount];
                _animationMeshBounds[useFirst ? 0 : 1] = nextBounds;
            }
            Array.Copy(_staticMeshBounds, nextBounds, _staticMeshBounds.Length);
            ScenePicker.ComputeMeshBounds(dynamicMeshes, nextBounds.AsSpan(_staticMeshBounds.Length));
        }

        List<int> nextShadows = _activeShadowSpriteIndicesScratch;
        nextShadows.Clear();
        for (int i = 0; i < _staticShadowSpriteIndices.Length; i++)
        {
            nextShadows.Add(_staticShadowSpriteIndices[i]);
        }

        int totalSprites = _staticSpriteCount + frame.Sprites.Count;
        List<OrderedDrawEntry> dynamicEntries = _dynamicEntriesScratch;
        dynamicEntries.Clear();
        int neededEntries = frame.Sprites.Count + dynamicMeshes.Count;
        if (dynamicEntries.Capacity < neededEntries)
        {
            dynamicEntries.Capacity = neededEntries;
        }

        List<int> nextDynShadows = _dynamicShadowSpriteIndicesScratch;
        nextDynShadows.Clear();
        for (int i = 0; i < _staticDynamicShadowSpriteIndices.Length; i++)
        {
            nextDynShadows.Add(_staticDynamicShadowSpriteIndices[i]);
        }
        for (int offset = 0; offset < frame.Sprites.Count; offset++)
        {
            LotScene.Sprite sprite = frame.Sprites[offset];
            int spriteIndex = _staticSpriteCount + offset;
            if (sprite.DynamicShadow == true && sprite.DepthTexture is not null)
            {
                nextDynShadows.Add(spriteIndex);
            }
            if (HasFloorShadow(sprite))
            {
                nextShadows.Add(spriteIndex);
            }
            dynamicEntries.Add(new OrderedDrawEntry(
                sprite.Level ?? 1,
                sprite.Layer ?? 0,
                sprite.Depth ?? spriteIndex,
                false,
                spriteIndex,
                SceneDrawItem.Sprite(spriteIndex)));
        }

        for (int offset = 0; offset < dynamicMeshes.Count; offset++)
        {
            LotScene.Mesh mesh = dynamicMeshes[offset];
            int meshIndex = _staticMeshCount + offset;
            dynamicEntries.Add(new OrderedDrawEntry(
                mesh.Level ?? 1,
                mesh.Layer ?? 1,
                mesh.Depth,
                true,
                meshIndex,
                SceneDrawItem.Mesh(meshIndex)));
        }

        CollectionsMarshal.AsSpan(dynamicEntries).Sort(new OrderedDrawEntryComparer(totalSprites));

        List<SceneDrawItem> nextMerged = _drawItemsScratch;
        nextMerged.Clear();
        int mergedCount = _staticDrawEntries.Count + dynamicEntries.Count;
        if (nextMerged.Capacity < mergedCount)
        {
            nextMerged.Capacity = mergedCount;
        }

        int s = 0;
        int d = 0;
        while (s < _staticDrawEntries.Count && d < dynamicEntries.Count)
        {
            OrderedDrawEntry staticEntry = _staticDrawEntries[s];
            OrderedDrawEntry dynEntry = dynamicEntries[d];
            if (OrderedDrawEntry.Compare(in staticEntry, in dynEntry, totalSprites) < 0)
            {
                nextMerged.Add(staticEntry.Item);
                s += 1;
            }
            else
            {
                nextMerged.Add(dynEntry.Item);
                d += 1;
            }
        }

        while (s < _staticDrawEntries.Count)
        {
            nextMerged.Add(_staticDrawEntries[s].Item);
            s += 1;
        }

        while (d < dynamicEntries.Count)
        {
            nextMerged.Add(dynamicEntries[d].Item);
            d += 1;
        }

        // All fallible uploads & mesh builds succeeded; commit state atomically together.
        if (_sceneTextures.Count > keepCount)
        {
            _sceneTextures.RemoveRange(keepCount, _sceneTextures.Count - keepCount);
        }

        if (_sceneMasks.Count > keepCount)
        {
            _sceneMasks.RemoveRange(keepCount, _sceneMasks.Count - keepCount);
        }

        _deferredPixelTextures.Clear();

        if (frame.Textures.Count > 0)
        {
            bool anyMissingMask = false;
            for (int offset = 0; offset < frame.Textures.Count; offset++)
            {
                LotScene.Texture image = frame.Textures[offset];
                int index = _sceneTextures.Count;
                GPUTexture texture = resolvedNew[offset]!;
                _sceneTextures.Add(texture);
                _textureIndexByFile[image.File] = index;
                if (!anyMissingMask && _sceneMasks.Count == index)
                {
                    _sceneMasks.Add(resolvedMasks[offset]);
                }
                else
                {
                    anyMissingMask = true;
                }
            }

            for (int offset = 0; offset < frame.Textures.Count; offset++)
            {
                LotScene.Texture image = frame.Textures[offset];
                string key = AnimationTexturePath(SceneRoot, image.File);
                if (!_cachedTextures.ContainsKey(key))
                {
                    CacheDynamicTexture(resolvedNew[offset]!, resolvedMasks[offset], key);
                }
            }

            if (anyMissingMask)
            {
                _deferredPixelTextures = [.. updated.Textures];
            }
        }

        RetireDistinctBuffers(_meshSlices, startIndex: 0, excludeSlices: _staticMeshSlices);
        _meshSlices.Clear();
        _meshSlices.AddRange(_staticMeshSlices);
        for (int i = 0; i < dynamicSlices.Count; i++)
        {
            _meshSlices.Add(dynamicSlices[i]);
        }

        _meshBounds = nextBounds;
        (_dynamicMeshHashes, _dynamicMeshHashesScratch) = (_dynamicMeshHashesScratch, _dynamicMeshHashes);
        (_activeShadowSpriteIndices, _activeShadowSpriteIndicesScratch) = (_activeShadowSpriteIndicesScratch, _activeShadowSpriteIndices);
        (_dynamicShadowSpriteIndices, _dynamicShadowSpriteIndicesScratch) = (_dynamicShadowSpriteIndicesScratch, _dynamicShadowSpriteIndices);
        (_drawItems, _drawItemsScratch) = (_drawItemsScratch, _drawItems);
        SplitBuriedItems(updated);

        if (!ReferenceEquals(updated.VoxelMap?.Pixels, _uploadedVoxelPixels))
        {
            Retire(_voxelMap);
            _voxelMap = MakeVoxelMap(updated);
            _uploadedVoxelPixels = updated.VoxelMap?.Pixels;
        }

        _hasDynamicShadowSprites = _dynamicShadowSpriteIndices.Count > 0;
        Scene = updated;
        ReleaseSupersededVertices(frame);
        HasRenderableOverlayContent = _hasStaticRenderableMesh ||
                                      updated.Sprites.Count > 0 ||
                                      dynamicMeshes.Count > 0;
        _picker = null;
        _pickerDirty = true;
        _cachedObjectHit = null;
        _cachedWallHit = null;
        _animationSequence = frame.Sequence;
    }

    private void ReleaseSupersededVertices(SceneAnimation applied)
    {
        if (applied.IsTrustedInProcess)
        {
            _pooledVertexFrames.Enqueue(applied);
        }

        while (_pooledVertexFrames.Count > PooledVertexFramesRetained)
        {
            foreach (SceneAnimation.Mesh mesh in _pooledVertexFrames.Dequeue().Meshes)
            {
                if (mesh.DirectVertices is { } vertices)
                {
                    MeshVertexPool.Return(vertices);
                }
            }
        }
    }

    private ScenePicker? EnsurePicker()
    {
        if (!_pickerDirty && _picker is not null)
        {
            return _picker;
        }

        if (Scene is null)
        {
            return null;
        }

        if (_deferredPixelTextures.Count > 0 && SceneRoot is not null)
        {
            string standardizedRoot = ResolveRealPath(SceneRoot);
            Dictionary<string, int> existingByFile = new(_sceneMasks.Count);
            int limit = Math.Min(_sceneMasks.Count, Scene.Textures.Count);
            for (int i = 0; i < limit; i++)
            {
                existingByFile.TryAdd(Scene.Textures[i].File, i);
            }

            List<LotScene.Texture> unread = [];
            Dictionary<string, PickerAlphaMask> unreadMap = new();
            foreach (LotScene.Texture image in _deferredPixelTextures)
            {
                if (!existingByFile.ContainsKey(image.File) && unreadMap.TryAdd(image.File, default))
                {
                    unread.Add(image);
                }
            }

            if (unread.Count > 0)
            {
                List<byte[]> loaded;
                try
                {
                    loaded = LotScene.ReadPixels(unread, standardizedRoot);
                }
                catch
                {
                    return null;
                }

                for (int i = 0; i < unread.Count; i++)
                {
                    unreadMap[unread[i].File] = PickerAlphaMask.FromTexture(unread[i], loaded[i]);
                }
            }

            foreach (LotScene.Texture image in _deferredPixelTextures)
            {
                if (existingByFile.TryGetValue(image.File, out int existingIndex))
                {
                    _sceneMasks.Add(_sceneMasks[existingIndex]);
                }
                else if (unreadMap.TryGetValue(image.File, out PickerAlphaMask mask))
                {
                    int newIndex = _sceneMasks.Count;
                    _sceneMasks.Add(mask);
                    existingByFile[image.File] = newIndex;
                }
                else
                {
                    return null;
                }
            }

            _deferredPixelTextures.Clear();
        }

        if (_sceneMasks.Count != Scene.Textures.Count)
        {
            return null;
        }

        IReadOnlyList<LotScene.Mesh> allMeshes = Scene.Meshes ?? [];
        Vector4[]? precomputedBounds = _meshBounds.Length == allMeshes.Count
            ? _meshBounds
            : null;

        var built = new ScenePicker(Scene, _sceneMasks, _drawItems, precomputedBounds);
        _picker = built;
        _pickerDirty = false;
        return built;
    }

    internal (string File, int Pixel)? RecolourSample(Vector2 point, Vector2 canvas, int id)
    {
        if (Scene is not { } scene || PickScenePoint(point, canvas) is not { } location ||
            EnsurePicker() is not { } picker || Viewport(canvas) is not { } viewport) return null;
        var zoom = AssetZoomForScale(viewport.Scale, EffectiveVisualZoom);
        if (picker.Hit(location, zoom, out var sample)?.ObjectID != id &&
            (zoom == EffectiveVisualZoom || picker.Hit(location, EffectiveVisualZoom, out sample)?.ObjectID != id))
            return null;
        if (sample is not { } hit) return null;
        var image = scene.Textures[hit.Texture];
        int x = Math.Min(image.Width - 1, (int)(hit.Uv.X * image.Width));
        int y = Math.Min(image.Height - 1, (int)(hit.Uv.Y * image.Height));
        return (image.File, y * image.Width + x);
    }

    internal ScenePicker.HitResult? SampleAt(Vector2 point, Vector2 canvas) =>
        PickScenePoint(point, canvas) is { } location ? EnsurePicker()?.Hit(location, EffectiveVisualZoom) : null;

    private Vector2? PickScenePoint(Vector2 point, Vector2 canvas)
    {
        if (point.X < 0f || point.Y < 0f || point.X >= canvas.X || point.Y >= canvas.Y ||
            Viewport(canvas) is not { } viewport)
        {
            return null;
        }

        return (point - viewport.Origin) / viewport.Scale;
    }

    private List<GPUBuffer?> MakeMeshes(
        IReadOnlyList<LotScene.Mesh> meshes,
        float previewScale,
        float maxProjectedY,
        float centerV,
        out float maxTurntableSpan)
    {
        bool hasTurntableBasis = previewScale > 0f && float.IsFinite(previewScale) && float.IsFinite(maxProjectedY) && float.IsFinite(centerV);
        float maxRadius = 0f;
        List<GPUBuffer?> result = new(meshes.Count);
        foreach (LotScene.Mesh mesh in meshes)
        {
            var vertices = new AvatarVertex[mesh.Vertices.Count];
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                LotScene.MeshVertex v = mesh.Vertices[i];
                Vector2 padding = Vector2.Zero;
                if (hasTurntableBasis)
                {
                    float pointY = maxProjectedY - (0.97f - v.Y) / previewScale;
                    float vCoord = (((0.62f - v.Z) / 0.003f) + 0.0204124145f * (pointY - 158f)) / 1.32659863f;
                    float sv = 32f * previewScale * (vCoord - centerV);
                    float su = v.X - 0.5f;
                    float radius = MathF.Sqrt(su * su + sv * sv);
                    if (radius > maxRadius) maxRadius = radius;
                    padding = new Vector2(sv, previewScale);
                }

                vertices[i] = new AvatarVertex
                {
                    Position = new Vector4(v.X, v.Y, v.Z, 1f),
                    Uv = new Vector2(v.U, v.V),
                    Padding = padding,
                    Normal = new Vector4(v.NX, v.NY, v.NZ, 0f),
                };
            }

            result.Add(GPU.MakeStorageBuffer(vertices));
        }

        maxTurntableSpan = maxRadius * 2f;
        return result;
    }
}

public struct UIDraw
{
    public UITexture Texture { get; set; }
    public Vector4 Rect { get; set; }
    public Vector4 UV { get; set; }
    public float Opacity { get; set; }

    public UIDraw()
    {
        Texture = default!;
        Rect = Vector4.Zero;
        UV = new Vector4(0f, 0f, 1f, 1f);
        Opacity = 1f;
    }

    public UIDraw(UITexture texture, Vector4 rect, Vector4? uv = null, float opacity = 1f)
    {
        Texture = texture;
        Rect = rect;
        UV = uv ?? new Vector4(0f, 0f, 1f, 1f);
        Opacity = opacity;
    }
}
