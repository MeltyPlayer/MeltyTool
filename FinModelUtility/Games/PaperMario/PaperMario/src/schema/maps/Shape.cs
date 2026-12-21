using fin.data.queues;

using schema.binary;
using schema.binary.attributes;

namespace pm.schema.maps;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/magcius/noclip.website/blob/main/src/PaperMario64/map_shape.ts#L64
/// </summary>
[BinarySchema]
public sealed partial class Shape : IBinaryDeserializable {
  public const uint BASE_RAM_ADDRESS = 0x80210000;

  public static uint ConvertRamAddressToOffset(uint ramAddress)
    => ramAddress == 0 ? 0 : ramAddress - BASE_RAM_ADDRESS;

  public uint ModelTreeRootRamAddress { get; set; }
  public uint VertexTableRamAddress { get; set; }
  public uint ModelNameTableRamAddress { get; set; }
  public uint ColliderNameTableRamAddress { get; set; }
  public uint ZoneNameTableRamAddress { get; set; }

  [RAtPointer(nameof(ModelTreeRootRamAddress), PointerOrigin = BASE_RAM_ADDRESS)]
  public ModelTreeNode ModelTreeRoot { get; } = new();

  [RLogic]
  private void AddNames_(IBinaryReader br) {
    br.ScopedReadAt(
        ConvertRamAddressToOffset(this.ModelNameTableRamAddress),
        () => {
          var modelTreeNodeQueue = new FinQueue<ModelTreeNode>(this.ModelTreeRoot);
          while (modelTreeNodeQueue.TryDequeue(out var modelTreeNode)) {
            if (modelTreeNode.Type == InternalType.ROOT) {
              modelTreeNode.Name = "root";
            } else {
              var nameRamAddress = br.ReadUInt32();
              var nameOffset = Shape.ConvertRamAddressToOffset(nameRamAddress);

              modelTreeNode.Name = br.ScopedReadAt(nameOffset, () => br.ReadString(Math.Min(br.Length - br.Position, 0x30)));
            }

            modelTreeNodeQueue.Enqueue(modelTreeNode.GroupData?.Children ?? []);
          }
        });
  }
}