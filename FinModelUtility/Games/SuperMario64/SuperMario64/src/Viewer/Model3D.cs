using System.Numerics;

using f3dzex2.image;
using f3dzex2.model;

using fin.io;
using fin.io.bundles;
using fin.model;

using sm64.LevelInfo;
using sm64.memory;
using sm64.scripts;
using sm64.Scripts;

namespace sm64 {
  public sealed class Model3DLods {
    private readonly IN64Hardware<ISm64Memory> sm64Hardware_;
    private readonly IFileBundle? fileBundle_;
    private readonly IReadOnlySet<IReadOnlyStandaloneFile>? files_;
    private List<DlModelBuilder> lods2_ = [];

    public Model3DLods(
        IN64Hardware<ISm64Memory> sm64Hardware,
        IFileBundle? fileBundle = null,
        IReadOnlySet<IReadOnlyStandaloneFile>? files = null) {
      this.sm64Hardware_ = sm64Hardware;
      this.fileBundle_ = fileBundle;
      this.files_ = files;
      this.AddLod(null);
    }

    public byte? GeoSegment { get; set; }
    public uint GeoOffset { get; set; }
    public byte? GeoAreaId { get; set; }
    public bool IsAreaModel { get; init; }
    public bool BuildSkeletonForAnimatedParts { get; init; }
    public Dictionary<int, IBone> AnimatedBones { get; } = new();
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
      this.lods2_.Add(new(this.sm64Hardware_, this.fileBundle_, this.files_));
    }

    public Model3DLods RebuildWithIdlePose(Level lvl, Sm64IdlePose idlePose) {
      if (this.GeoSegment == null) {
        return this;
      }

      var posedMemory = this.sm64Hardware_.Memory is Sm64Memory existingSm64Memory
          ? existingSm64Memory.WithAreaId(this.GeoAreaId)
          : this.sm64Hardware_.Memory;

      var hardware = new N64Hardware<ISm64Memory> {
          Memory = (posedMemory as ISm64Memory) ??
                   new Sm64Memory { AreaId = this.GeoAreaId },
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
                      GeoDrawingLayer drawingLayer = GeoDrawingLayer.OPAQUE_WITH_AA,
                      IBoneWeights? activeBoneWeights = null,
                      Matrix4x4? vertexMatrix = null) {
      var rdp = this.sm64Hardware_.Rdp;
      var rsp = this.sm64Hardware_.Rsp;
      var previousOtherModeL = rdp.OtherModeL;
      var previousBoneWeights = rsp.ActiveBoneWeights;
      var previousMatrix = this.Current2.Matrix;
      rdp.OtherModeL = GetDefaultOtherModeL_(drawingLayer);
      rsp.ActiveBoneWeights = activeBoneWeights;
      try {
        var displayList = new F3dParser().Parse(this.sm64Hardware_.Memory, address);
        this.Current2.Matrix = vertexMatrix ??
                               (activeBoneWeights != null
                                   ? Matrix4x4.Identity
                                   : (this.Node?.matrix.Impl ?? Matrix4x4.Identity));
        this.Current2.AddDl(displayList);
      } finally {
        this.Current2.Matrix = previousMatrix;
        rsp.ActiveBoneWeights = previousBoneWeights;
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