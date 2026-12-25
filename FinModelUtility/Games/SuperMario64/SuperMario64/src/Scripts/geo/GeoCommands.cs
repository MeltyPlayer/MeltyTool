using fin.schema;
using fin.schema.vector;

using schema.binary;
using schema.binary.attributes;

using sm64.scripts.geo;

namespace sm64.scripts {
  public enum GeoCommandId : byte {
    BRANCH_AND_STORE = 0x00,
    TERMINATE = 0x01,
    BRANCH = 0x02,
    RETURN_FROM_BRANCH = 0x03,
    OPEN_NODE = 0x04,
    CLOSE_NODE = 0x05,
    VIEWPORT = 0x08,
    ORTHO_MATRIX = 0x09,
    CAMERA_FRUSTUM = 0x0A,
    START_LAYOUT = 0x0B,
    TOGGLE_DEPTH_BUFFER = 0x0C,
    SET_RENDER_RANGE = 0x0D,
    SWITCH = 0x0E,
    CAMERA_LOOK_AT = 0x0F,
    TRANSLATE_AND_ROTATE = 0x10,
    TRANSLATE = 0x11,
    ROTATE = 0x12,
    ANIMATED_PART = 0x13,
    BILLBOARD = 0x14,
    DISPLAY_LIST = 0x15,
    SHADOW = 0x16,
    OBJECT_LIST = 0x17,
    DISPLAY_LIST_FROM_ASM = 0x18,
    BACKGROUND = 0x19,
    NOOP_1A = 0x1A,
    HELD_OBJECT = 0x1C,
    SCALE = 0x1D,
    CULLING_RADIUS = 0x20,
  }

  public enum GeoDrawingLayer : byte {
    OPAQUE_NO_AA,
    OPAQUE_WITH_AA,
    DECALS,
    INTERSECTING_POLYGONS,
    TRANSPARENT_PIXELS,
    BLENDING1,
    BLENDING2,
    BLENDING3
  }

  public enum GeoTranslateAndRotateFormat : byte {
    TRANSLATION_AND_ROTATION,
    TRANSLATION,
    ROTATION,
    YAW
  }

  public interface IGeoCommandList {
    IReadOnlyList<IGeoCommand> Commands { get; }
  }

  public interface IGeoCommand {
    GeoCommandId Id { get; }
  }

  public interface IGeoCommandWithDisplayList : IGeoCommand {
    GeoDrawingLayer DrawingLayer { get; }
    uint? DisplayListSegmentedAddress { get; }
  }

  public interface IGeoCommandWithBranch : IGeoCommand {
    bool StoreReturnAddress { get; }
    IGeoCommandList? GeoCommandList { get; }
  }

  [BinarySchema]
  public sealed partial class GeoBranchAndStoreCommand
      : IGeoCommandWithBranch, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.BRANCH_AND_STORE;

    [IntegerFormat(IntegerType.UInt24)]
    private uint padding_;

    [Ignore]
    public bool StoreReturnAddress => true;

    public uint GeoCommandSegmentedAddress { get; set; }

    [Ignore]
    public IGeoCommandList? GeoCommandList { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoTerminateCommand
      : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.TERMINATE;

    [IntegerFormat(IntegerType.UInt24)]
    private uint padding_;
  }

  [BinarySchema]
  public sealed partial class GeoBranchCommand
      : IGeoCommandWithBranch, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.BRANCH;

    [IntegerFormat(IntegerType.Byte)]
    public bool StoreReturnAddress { get; set; }

    private readonly ushort padding_ = 0;

    public uint GeoCommandSegmentedAddress { get; set; }

    [Ignore]
    public IGeoCommandList? GeoCommandList { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoReturnFromBranchCommand
      : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.RETURN_FROM_BRANCH;

    [IntegerFormat(IntegerType.UInt24)]
    private uint padding_;
  }

  [BinarySchema]
  public sealed partial class GeoOpenNodeCommand : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.OPEN_NODE;

    [IntegerFormat(IntegerType.UInt24)]
    private uint padding_;
  }

  [BinarySchema]
  public sealed partial class
      GeoCloseNodeCommand : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.CLOSE_NODE;

    [IntegerFormat(IntegerType.UInt24)]
    private uint padding_;
  }

  [BinarySchema]
  public sealed partial class GeoViewportCommand : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.VIEWPORT;
    private readonly byte padding_ = 0;

    public short NumEntries { get; set; }
    public short X { get; set; }
    public short Y { get; set; }
    public short Width { get; set; }
    public short Height { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoOrthoMatrixCommand
      : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.ORTHO_MATRIX;
    private readonly byte padding_ = 0;

    public short NearPlane { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoCameraFrustumCommand
      : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.CAMERA_FRUSTUM;

    [IntegerFormat(IntegerType.Byte)]
    public bool EnableFrustumFunc { get; private set; }

    public short FieldOfView { get; set; }
    public short Near { get; set; }
    public short Far { get; set; }

    [RIf(nameof(EnableFrustumFunc))]
    public uint? FrustumFuncSegmentedAddress { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoStartLayoutCommand
      : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.START_LAYOUT;

    [IntegerFormat(IntegerType.UInt24)]
    private uint padding_;
  }

  [BinarySchema]
  public sealed partial class GeoToggleDepthBufferCommand
      : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.TOGGLE_DEPTH_BUFFER;

    [IntegerFormat(IntegerType.Byte)]
    public bool Enable { get; set; }

    private readonly ushort padding_ = 0;
  }


  [BinarySchema]
  public sealed partial class GeoSetRenderRangeCommand
      : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.SET_RENDER_RANGE;

    [IntegerFormat(IntegerType.UInt24)]
    private uint padding_;

    public short MinimumDistance { get; set; }
    public short MaximumDistance { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoSwitchCommand : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.SWITCH;
    private readonly byte padding_ = 0;

    public short InitialSelectedCase { get; set; }

    public uint CaseSelectorSegmentedAddress { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoCameraLookAtCommand
      : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.CAMERA_LOOK_AT;
    private readonly byte padding_ = 0;

    public short CameraType { get; set; }
    public Vector3s EyePosition { get; } = new();
    public Vector3s FocusPosition { get; } = new();
    public uint Function { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoTranslateAndRotateCommand
      : IGeoCommandWithDisplayList, IBinaryDeserializable {
    public GeoCommandId Id => GeoCommandId.TRANSLATE_AND_ROTATE;

    /// <summary>
    ///   Determines whether display list is enabled.
    ///
    ///   Determines how the translation/rotation params are stored.
    /// </summary>
    public byte Params { get; set; }

    [Ignore]
    public GeoDrawingLayer DrawingLayer
      => GeoUtils.GetDrawingLayerFromParams(this.Params);

    [Ignore]
    public bool HasDisplayList
      => GeoUtils.IsDisplayListAndDrawingLayerEnabled(this.Params);

    [Ignore]
    public GeoTranslateAndRotateFormat Format
      => GeoUtils.GetTranslateAndRotateFormat(this.Params);

    [Ignore]
    private bool IsTranslationAndRotation_
      => this.Format == GeoTranslateAndRotateFormat.TRANSLATION_AND_ROTATION;

    [Ignore]
    private bool HasTranslation_
      => this.Format is GeoTranslateAndRotateFormat.TRANSLATION_AND_ROTATION
                        or GeoTranslateAndRotateFormat.TRANSLATION;

    [Ignore]
    private bool HasRotation_
      => this.Format is GeoTranslateAndRotateFormat.TRANSLATION_AND_ROTATION
                        or GeoTranslateAndRotateFormat.ROTATION;

    [Ignore]
    private bool IsYaw_ => this.Format == GeoTranslateAndRotateFormat.YAW;

    [RIf(nameof(IsTranslationAndRotation_))]
    private ushort? translationAndRotationPadding_;

    [RIf(nameof(HasTranslation_))]
    private Vector3s? translation_;

    [RIf(nameof(HasRotation_))]
    private Vector3s? rotation_;

    [RIf(nameof(IsYaw_))]
    private short? yaw_;

    [Ignore]
    private Vector3s? fallbackTranslation_;

    [Ignore]
    private Vector3s? fallbackRotation_;

    [Ignore]
    public Vector3s Translation
      => this.translation_ ?? (this.fallbackTranslation_ ??= new());

    [Ignore]
    public Vector3s Rotation
      => this.rotation_ ??
         (this.fallbackRotation_ ??= new() { Y = this.yaw_ ?? 0 });

    [RIf(nameof(HasDisplayList))]
    public uint? DisplayListSegmentedAddress { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoTranslationCommand
      : IGeoCommandWithDisplayList, IBinaryDeserializable {
    public GeoCommandId Id => GeoCommandId.TRANSLATE;

    /// <summary>
    ///   Determines whether display list is enabled.
    /// </summary>
    public byte Params { get; set; }

    [Ignore]
    public GeoDrawingLayer DrawingLayer
      => GeoUtils.GetDrawingLayerFromParams(this.Params);

    public Vector3s Translation { get; } = new();

    [Ignore]
    public bool HasDisplayList
      => GeoUtils.IsDisplayListAndDrawingLayerEnabled(this.Params);

    [RIf(nameof(HasDisplayList))]
    public uint? DisplayListSegmentedAddress { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoRotationCommand
      : IGeoCommandWithDisplayList, IBinaryDeserializable {
    public GeoCommandId Id => GeoCommandId.ROTATE;

    /// <summary>
    ///   Determines whether display list is enabled.
    /// </summary>
    public byte Params { get; set; }

    [Ignore]
    public GeoDrawingLayer DrawingLayer
      => GeoUtils.GetDrawingLayerFromParams(this.Params);

    public Vector3s Rotation { get; } = new();

    [Ignore]
    public bool HasDisplayList
      => GeoUtils.IsDisplayListAndDrawingLayerEnabled(this.Params);

    [RIf(nameof(HasDisplayList))]
    public uint? DisplayListSegmentedAddress { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoAnimatedPartCommand
      : IGeoCommandWithDisplayList, IBinaryDeserializable {
    public GeoCommandId Id => GeoCommandId.ANIMATED_PART;

    public GeoDrawingLayer DrawingLayer { get; set; }

    public Vector3s Translation { get; } = new();

    public uint DisplayListSegmentedAddress { get; set; }

    [Ignore]
    uint? IGeoCommandWithDisplayList.DisplayListSegmentedAddress
      => this.DisplayListSegmentedAddress == 0
          ? null
          : this.DisplayListSegmentedAddress;
  }

  [BinarySchema]
  public sealed partial class GeoBillboardCommand
      : IGeoCommandWithDisplayList, IBinaryDeserializable {
    public GeoCommandId Id => GeoCommandId.BILLBOARD;

    /// <summary>
    ///   Determines whether display list is enabled.
    /// </summary>
    public byte Params { get; set; }

    [Ignore]
    public GeoDrawingLayer DrawingLayer
      => GeoUtils.GetDrawingLayerFromParams(this.Params);

    public Vector3s Translation { get; } = new();

    [Ignore]
    public bool HasDisplayList
      => GeoUtils.IsDisplayListAndDrawingLayerEnabled(this.Params);

    [RIf(nameof(HasDisplayList))]
    public uint? DisplayListSegmentedAddress { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoDisplayListCommand
      : IGeoCommandWithDisplayList, IBinaryDeserializable {
    public GeoCommandId Id => GeoCommandId.DISPLAY_LIST;
    public GeoDrawingLayer DrawingLayer { get; set; }
    private readonly ushort padding_ = 0;

    public uint DisplayListSegmentedAddress { get; set; }

    [Ignore]
    uint? IGeoCommandWithDisplayList.DisplayListSegmentedAddress
      => this.DisplayListSegmentedAddress == 0
          ? null
          : this.DisplayListSegmentedAddress;
  }

  [BinarySchema]
  public sealed partial class GeoShadowCommand : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.SHADOW;
    private readonly byte padding_ = 0;

    public short ShadowType { get; set; }
    public short ShadowSolidity { get; set; }
    public short ShadowScale { get; set; }
  }

  [BinarySchema]
  public sealed partial class
      GeoObjectListCommand : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.OBJECT_LIST;

    [IntegerFormat(IntegerType.UInt24)]
    private uint padding_;
  }

  [BinarySchema]
  public sealed partial class GeoDisplayListFromAsm
      : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.DISPLAY_LIST_FROM_ASM;

    private readonly byte padding_ = 0;

    public ushort Params { get; set; }
    public uint AsmSegmentedAddress { get; set; }
  }

  [BinarySchema]
  public sealed partial class
      GeoBackgroundCommand : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.BACKGROUND;

    private readonly byte padding_ = 0;

    public short BackgroundIdOrColor { get; set; }

    public uint BackgroundFunc { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoNoopCommand : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id { get; set; }

    [IntegerFormat(IntegerType.UInt24)]
    private readonly uint padding1_ = 0;

    private readonly uint padding2_ = 0;
  }

  [BinarySchema]
  public sealed partial class
      GeoHeldObjectCommand : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.HELD_OBJECT;

    [Unknown]
    public byte Unk { get; set; }

    public Vector3s Offset { get; } = new();

    public uint Func { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoScaleCommand
      : IGeoCommandWithDisplayList, IBinaryDeserializable {
    public GeoCommandId Id => GeoCommandId.SCALE;

    /// <summary>
    ///   Determines whether display list is enabled.
    /// </summary>
    public byte Params { get; set; }

    [Ignore]
    public GeoDrawingLayer DrawingLayer
      => GeoUtils.GetDrawingLayerFromParams(this.Params);

    private readonly ushort padding_ = 0;

    public uint Scale { get; set; }

    [Ignore]
    public bool HasDisplayList
      => GeoUtils.IsDisplayListAndDrawingLayerEnabled(this.Params);

    [RIf(nameof(HasDisplayList))]
    public uint? DisplayListSegmentedAddress { get; set; }
  }

  [BinarySchema]
  public sealed partial class GeoCullingRadiusCommand
      : IGeoCommand, IBinaryConvertible {
    public GeoCommandId Id => GeoCommandId.CULLING_RADIUS;

    private readonly byte padding_ = 0;

    public short CullingRadius { get; set; }
  }
}