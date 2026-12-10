using schema.binary;
using schema.binary.attributes;

namespace gdl.schema.objects;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/haekb/io_scene_gdl/blob/master/src/model.py#L16
/// </summary>
[BinarySchema]
[Endianness(Endianness.LittleEndian)]
public sealed partial class Objects : IBinaryDeserializable {
  [StringLength(32)]
  public string DirectoryName { get; set; }

  [StringLength(32)]
  public string Name { get; set; }

  public uint Version { get; set; }

  private uint objectCount_;
  private uint textureCount_;
  private uint objectDefinitionCount_;
  private uint textureDefinitionCount_;

  private uint objectPointer_;
  private uint texturePointer_;
  private uint objectDefinitionPointer_;
  private uint textureDefinitionPointer_;

  public uint SubObjectPointer { get; set; }
  public uint GeometryPointer { get; set; }
  public uint ObjectEndPointer { get; set; }

  public uint TextureStart { get; set; }
  public uint TextureEnd { get; set; }
  public uint TextureBits { get; set; }
  public short LmTexFirst { get; set; }
  public ushort LmTexNum { get; set; }
  public uint TextureInfo { get; set; }

  [RAtPosition(nameof(objectPointer_))]
  [RSequenceLength(nameof(objectCount_))]
  public Object[] RootObjects { get; set; }

  [RAtPosition(nameof(texturePointer_))]
  [RSequenceLength(nameof(textureCount_))]
  public Texture[] Textures { get; set; }

  [RAtPosition(nameof(objectDefinitionPointer_))]
  [RSequenceLength(nameof(objectDefinitionCount_))]
  public ObjectDefinition[] ObjectDefinitions { get; set; }

  [RAtPosition(nameof(textureDefinitionPointer_))]
  [RSequenceLength(nameof(textureDefinitionCount_))]
  public TextureDefinition[] TextureDefinitions { get; set; }
}