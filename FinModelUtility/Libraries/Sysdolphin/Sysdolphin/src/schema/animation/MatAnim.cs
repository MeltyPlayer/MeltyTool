using schema.binary;
using schema.binary.attributes;

namespace sysdolphin.schema.animation;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/Ploaj/HSDLib/blob/b7554d5c753cca2d50090cdd7366afe64dd8f175/HSDRaw/Common/Animation/HSD_MatAnim.cs#L3
/// </summary>
[BinarySchema]
public sealed partial class MatAnim : IDatLinkedListNode<MatAnim>,
                               IBinaryDeserializable {
  public uint NextSiblingOffset { get; set; }
  public uint AObjOffset { get; set; }
  public uint TexAnimOffset { get; set; }

  [IntegerFormat(SchemaIntegerType.Int32)]
  public bool RenderAnim { get; set; }


  [RAtPointerOrNull(nameof(NextSiblingOffset))]
  public MatAnim? NextSibling { get; set; }

  [RAtPointerOrNull(nameof(AObjOffset))]
  public AObj? AObj { get; set; }
}