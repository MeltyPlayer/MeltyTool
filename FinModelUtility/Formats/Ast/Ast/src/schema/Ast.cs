using schema.binary;
using schema.binary.attributes;

namespace ast.schema;

public interface IAstBody : IBinaryDeserializable, IChildOf<Ast> {
  IReadOnlyList<short>[] DecodeChannelData();
}

[BinarySchema]
[Assert(nameof(IsSupportedChannelCount_))]
public sealed partial class Ast : IBinaryDeserializable {
  public StrmHeader StrmHeader { get; } = new();

  [Ignore]
  private AstAudioFormat Format_ => this.StrmHeader.Format;

  [SwitchOn(nameof(Format_))]
  [SwitchCase(AstAudioFormat.ADPCM, typeof(AstAdpcmBody))]
  [SwitchCase(AstAudioFormat.PCM16, typeof(AstPcm16Body))]
  private IAstBody body_ = null!;

  private bool IsSupportedChannelCount_() => this.StrmHeader.ChannelCount == 2;

  [Ignore]
  public IReadOnlyList<short>[] ChannelData => this.body_.DecodeChannelData();
}