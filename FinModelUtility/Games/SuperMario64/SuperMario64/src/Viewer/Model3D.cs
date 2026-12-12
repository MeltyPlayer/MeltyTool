using System.Numerics;

using f3dzex2.image;
using f3dzex2.model;

using sm64.LevelInfo;
using sm64.memory;
using sm64.scripts;
using sm64.Scripts;

namespace sm64 {
  public sealed class Model3DLods {
    private readonly IN64Hardware<ISm64Memory> sm64Hardware_;
    private List<DlModelBuilder> lods2_ = [];

    public Model3DLods(IN64Hardware<ISm64Memory> sm64Hardware) {
      this.sm64Hardware_ = sm64Hardware;
      this.AddLod(null);
    }

    public byte? GeoSegment { get; set; }
    public uint GeoOffset { get; set; }
    public byte? GeoAreaId { get; set; }
    public int AnimatedPartCount { get; set; }
    public (uint AnimTableSegmentedAddress, int AnimIndex)? DefaultAnimSource {
      get;
      set;
    }

    public IReadOnlyList<DlModelBuilder> Lods2 => this.lods2_;

    public DlModelBuilder HighestLod2
      => this.Lods2.OrderBy(lod => lod.GetNumberOfTriangles())
             .Last();


    public DlModelBuilder Current2 => this.Lods2.LastOrDefault()!;

    public GeoScriptNode? Node { get; set; }


    public void AddLod(GeoScriptNode? node) {
      this.lods2_.Add(new(this.sm64Hardware_));
    }

    public Model3DLods RebuildWithIdlePose(Level lvl, Sm64IdlePose idlePose) {
      if (this.GeoSegment == null) {
        return this;
      }

      var hardware = new N64Hardware<ISm64Memory> {
          Memory = new Sm64Memory { AreaId = this.GeoAreaId },
          Rsp = new Rsp(),
      };
      hardware.Rdp = new Rdp { Tmem = new NoclipTmem(hardware) };

      var posedModel = new Model3DLods(hardware) {
          GeoSegment = this.GeoSegment,
          GeoOffset = this.GeoOffset,
          GeoAreaId = this.GeoAreaId,
      };
      new GeoScriptsV2().parse(
          hardware.Memory,
          posedModel,
          ref lvl,
          this.GeoSegment.Value,
          this.GeoOffset,
          idlePose);
      return posedModel;
    }

    public void AddDl(uint address,
                      GeoDrawingLayer drawingLayer = GeoDrawingLayer.OPAQUE_WITH_AA) {
      var rdp = this.sm64Hardware_.Rdp;
      var previousOtherModeL = rdp.OtherModeL;
      rdp.OtherModeL = GetDefaultOtherModeL_(drawingLayer);
      try {
        rdp.ZMode = drawingLayer switch {
            GeoDrawingLayer.OPAQUE_NO_AA or GeoDrawingLayer.OPAQUE_WITH_AA =>
                ZMode.ZMODE_OPA,
            GeoDrawingLayer.INTERSECTING_POLYGONS => ZMode.ZMODE_INTER,
            GeoDrawingLayer.DECALS                => ZMode.ZMODE_DEC,
            _                                     => ZMode.ZMODE_XLU,
        };

        var displayList = new F3dParser().Parse(this.sm64Hardware_.Memory, address);
        this.Current2.Matrix = this.Node?.matrix.Impl ?? Matrix4x4.Identity;
        this.Current2.AddDl(displayList);
      } finally {
        rdp.OtherModeL = previousOtherModeL;
      }
    }

    private static uint GetDefaultOtherModeL_(GeoDrawingLayer drawingLayer)
      => drawingLayer switch {
          GeoDrawingLayer.OPAQUE_NO_AA           => 0x00552078u,
          GeoDrawingLayer.OPAQUE_WITH_AA         => 0x00552078u,
          GeoDrawingLayer.DECALS                 => 0x00552D58u,
          GeoDrawingLayer.INTERSECTING_POLYGONS  => 0x00552478u,
          GeoDrawingLayer.TRANSPARENT_PIXELS     => 0x00553078u,
          GeoDrawingLayer.BLENDING1              => 0x005049D8u,
          GeoDrawingLayer.BLENDING2              => 0x00504DD8u,
          GeoDrawingLayer.BLENDING3              => 0x005045D8u,
          _                                      => 0x00552078u,
      };
  }
}