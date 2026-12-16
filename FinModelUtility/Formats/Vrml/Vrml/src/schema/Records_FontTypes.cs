namespace vrml.schema;

public enum Family {
  SANS,
  SERIF,
  TYPEWRITER,
}

public enum Justify {
  BEGIN,
  FIRST,
  MIDDLE,
  END
}

public enum Style {
  BOLD,
  BOLD_ITALIC,
  ITALIC,
  PLAIN,
  REGULAR,
}

public record FontStyleNode : BNode {
  public Family Family { get; set; } = Family.SERIF;
  public bool Horizontal { get; set; } = true;
  public Justify MajorJustify { get; set; } = Justify.BEGIN;
  public Justify MinorJustify { get; set; } = Justify.FIRST;
  public string Language { get; set; } = "";
  public bool LeftToRight { get; set; } = true;
  public float Size { get; set; } = 1;
  public float Spacing { get; set; } = 1;
  public Style Style { get; set; } = Style.PLAIN;
  public bool TopToBottom { get; set; } = true;
}