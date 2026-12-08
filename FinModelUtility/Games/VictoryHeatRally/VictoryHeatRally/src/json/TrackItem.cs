namespace vhr.json;

public sealed class TrackItem {
  public float[]? my_array;
  public int? my_number;
  public TrackItemStruct? my_struct;
  public string? type;

  // Background (parsed per gml_GlobalScript_import_track / gml_GlobalScript_draw_parallax)
  public string[]? bgindex;
  public int[]? xoff;
  public int[]? xparallax;
  public int[]? yoff;
  public int[]? yparallax;

  // Other (parsed per gml_GlobalScript_import_track / gml_Object_obj_track_Create_0)
  public string? bgm;
  public string? floortex;
  public int? fog_enabled;
  public int? laps;
  public int? rally;
  public int? startpos;
  public string? spr_barrier;
  public int? timeofday;
  public string? track_name;
}