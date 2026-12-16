using schema.text.reader;

using vrml.schema;

namespace vrml.api;

public partial class VrmlParser {
  private static FontStyleNode ReadFontStyleNode_(ITextReader tr) {
    var fontStyle = new FontStyleNode();

    ReadFields_(
        tr,
        fieldName => {
          switch (fieldName) {
            case "family": {
              fontStyle.Family = ReadFamily_(tr);
              break;
            }
            case "horizontal": {
              fontStyle.Horizontal = ReadBool_(tr);
              break;
            }
            case "justify": {
              var (major, minor) = ReadJustifies_(tr);
              fontStyle.MajorJustify = major;
              fontStyle.MinorJustify = minor ?? Justify.FIRST;
              break;
            }
            case "language": {
              fontStyle.Language = ReadString_(tr);
              break;
            }
            case "leftToRight": {
              fontStyle.LeftToRight = ReadBool_(tr);
              break;
            }
            case "size": {
              fontStyle.Size = tr.ReadSingle();
              break;
            }
            case "spacing": {
              fontStyle.Spacing = tr.ReadSingle();
              break;
            }
            case "style": {
              fontStyle.Style = ReadStyle_(tr);
              break;
            }
            case "topToBottom": {
              fontStyle.TopToBottom = ReadBool_(tr);
              break;
            }
            default: throw new NotImplementedException();
          }
        });

    return fontStyle;
  }

  private static Family ReadFamily_(ITextReader tr) {
    foreach (var familyName in ReadStringArray_(tr)) {
      switch (familyName) {
        case "SANS":       return Family.SANS;
        case "SERIF":      return Family.SERIF;
        case "TYPEWRITER": return Family.TYPEWRITER;
      }
    }

    return Family.SERIF;
  }

  private static (Justify major, Justify? minor)
      ReadJustifies_(ITextReader tr) {
    var text = ReadStringArray_(tr);
    var major = text.Count > 0
        ? ReadJustify_(text[0], Justify.BEGIN)
        : Justify.BEGIN;
    var minor = text.Count > 1
        ? ReadJustify_(text[1], Justify.FIRST)
        : (Justify?) null;
    return (major, minor);
  }

  private static Justify ReadJustify_(string text, Justify defaultJustify)
    => text switch {
        ""       => defaultJustify,
        "BEGIN"  => Justify.BEGIN,
        "FIRST"  => Justify.FIRST,
        "MIDDLE" => Justify.MIDDLE,
        "END"    => Justify.END,
        _        => throw new ArgumentOutOfRangeException()
    };

  private static Style ReadStyle_(ITextReader tr)
    => ReadString_(tr) switch {
        "BOLD"        => Style.BOLD,
        "BOLDITALIC"  => Style.BOLD_ITALIC,
        "ITALIC"      => Style.ITALIC,
        "PLAIN" or "" => Style.PLAIN,
        "REGULAR"     => Style.REGULAR,
        _             => throw new ArgumentOutOfRangeException()
    };
}