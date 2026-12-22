using schema.binary;
using schema.binary.attributes;

namespace marioartist.schema.polygon_studio;

[BinarySchema]
public sealed partial class MeshData : IBinaryDeserializable, IChildOf<Ma3d1> {
  public Ma3d1 Parent { get; set; }

  [RAtPointer(nameof(Parent.Header.MeshDataOffset))]
  private MeshList_ meshes_ { get; } = new();

  [Ignore]
  public IReadOnlyList<Mesh> Meshes => this.meshes_.Meshes;

  [RLogic]
  private void ReadTextures_(IBinaryReader br) {
    br.ScopedReadAt(
        this.Parent.Header.TextureOffset,
        () => {
          br.PushBasePositionScope();

          foreach (var mesh in this.Meshes) {
            br.Position = mesh.TextureOffset;

            var textureWidth = 32;
            var textureHeight = 32 * (int) (mesh.TextureSize / 2048);

            mesh.Texture = new Argb1555Image(textureWidth, textureHeight);
            mesh.Texture.Read(br);
          }

          br.PopBasePositionScope();
        });
  }

  [BinarySchema]
  [BasePositionScope]
  private sealed partial class MeshList_
      : IBinaryDeserializable, IChildOf<MeshData> {
    public MeshData Parent { get; set; }

    [RElementCount(nameof(Parent.Parent.Header.MeshCount))]
    [RNextOffset(nameof(Mesh.NextMeshOffset))]
    public Mesh[] Meshes { get; private set; } = [];
  }
}