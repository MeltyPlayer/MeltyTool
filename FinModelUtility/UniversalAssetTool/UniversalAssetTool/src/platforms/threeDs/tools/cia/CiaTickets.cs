using schema.binary;
using schema.binary.attributes;

namespace uni.platforms.threeDs.tools.cia;

[BinarySchema]
[FixedSize(nameof(Parent.Header.TicketSize))]
public sealed partial class CiaTickets : IChildOf<Cia>, IBinaryDeserializable {
  public Cia Parent { get; set; }
}