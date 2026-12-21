using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.form;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/PartyPlanner64/PartyPlanner64/blob/980d043217823d0e5901ee93d3a50e36f728db10/packages/lib/models/FORM.ts#L523
/// </summary>
[BinarySchema]
public sealed partial class StrgData : IBinaryConvertible {
  [WElementCountOf(nameof(Strings))]
  private ushort stringCount_;

  [RElementCount(nameof(stringCount_))]
  [WCharCountOf(nameof(Strings))]
  private byte[] stringLengths_ = [];

  [RCharCount(nameof(stringLengths_))]
  public string[] Strings { get; private set; } = [];
}