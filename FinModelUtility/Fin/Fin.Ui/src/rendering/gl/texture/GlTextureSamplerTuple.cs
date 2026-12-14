using System.Runtime.CompilerServices;

using fin.data;
using fin.model;

using OpenTK.Graphics.OpenGL;

using TextureMinFilter = fin.model.TextureMinFilter;

namespace fin.ui.rendering.gl.texture;

public sealed record GlTextureSamplerTupleParams {
  public required GlTextureParams TextureParams { get; init; }
  public required GlSamplerParams SamplerParams { get; init; }
}

public sealed class GlTextureSamplerTuple : IGlTexture {
  private static ReferenceCountCacheDictionary<GlTextureSamplerTupleParams,
          GlTextureSamplerTuple>
      cache_ = new(
          prms => new GlTextureSamplerTuple(
              prms,
              GlTexture.FromParams(prms.TextureParams),
              GlSampler.FromParams(prms.SamplerParams)),
          (_, tuple) => {
            var handle = tuple.Handle;
            if (OpenGlFeatureService.SupportsBindlessTextures) {
              if (tuple.isHandleResident_) {
                tuple.Handle = UNDEFINED_ID;
                tuple.isHandleResident_ = false;
                GlUtil.RunOrEnqueueGlDeletion(
                    tuple.ownerState_,
                    () => GL.Arb.MakeTextureHandleNonResident(handle));
              }
            }

            tuple.texture_.Dispose();
            tuple.sampler_.Dispose();
            tuple.IsDisposed = true;
          });

  private readonly GlState? ownerState_ = GlUtil.CurrentState;
  private readonly GlTextureSamplerTupleParams params_;
  private readonly GlTexture texture_;
  private readonly GlSampler sampler_;

  private const int UNDEFINED_ID = -1;
  private bool isHandleResident_;

  public static GlTextureSamplerTuple FromTexture(IReadOnlyTexture texture) {
    return cache_.GetAndIncrement(new GlTextureSamplerTupleParams {
        TextureParams = GlTextureParams.FromTexture(texture),
        SamplerParams = GlSamplerParams.FromTexture(texture),
    });
  }

  public GlTextureSamplerTuple(
      GlTextureSamplerTupleParams prms,
      GlTexture texture,
      GlSampler sampler) {
    this.params_ = prms;
    this.texture_ = texture;
    this.sampler_ = sampler;

    if (prms.SamplerParams is {
            ThreePointFiltering: false,
            MinFilter: TextureMinFilter.NEAR_MIPMAP_NEAR
                       or TextureMinFilter.NEAR_MIPMAP_LINEAR
                       or TextureMinFilter.LINEAR_MIPMAP_NEAR
                       or TextureMinFilter.LINEAR_MIPMAP_LINEAR
        }) {
      texture.GenerateMipmapsIfHaventYet();
    }
  }

  ~GlTextureSamplerTuple() => this.ReleaseUnmanagedResources_();

  public bool IsDisposed { get; private set; }

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() {
    if (this.IsDisposed) {
      return;
    }

    this.IsDisposed = true;
    cache_.DecrementAndMaybeDispose(this.params_);
  }

  public int Id => this.texture_.Id;
  public long Handle { get; private set; } = UNDEFINED_ID;

  public void TryToMakeHandleResident() {
    if (OpenGlFeatureService.SupportsBindlessTextures &&
        !this.isHandleResident_) {
      this.Handle
          = GL.Arb.GetTextureSamplerHandle(this.texture_.Id, this.sampler_.Id);
      GL.Arb.MakeTextureHandleResident(this.Handle);
      this.isHandleResident_ = true;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Bind(int textureIndex = 0) {
    this.texture_.Bind(textureIndex);
    this.sampler_.Bind(textureIndex);
  }
}