using System.Text;

using fin.data;
using fin.data.lazy;
using fin.util.asserts;

using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public sealed partial class GlShaderProgram : IShaderProgram {
  private const bool ASSERT_COMPILATION = true;
  private const bool ASSERT_LINK = true;

  private bool isDisposed_;
  private readonly CachedShaderProgram cachedShaderProgram_;

  private sealed record CachedShader(int Id, GlState? OwnerState);

  private static ReferenceCountCacheDictionary<string, CachedShader>
      vertexShaderCache_ = new(
          src => new(CreateAndCompileShader_(src, ShaderType.VertexShader),
                     GlUtil.CurrentState),
          (_, shader) => {
            var id = shader.Id;
            if (id != UNDEFINED_ID) {
              GlUtil.RunOrEnqueueGlDeletion(
                  shader.OwnerState,
                  () => GL.DeleteShader(id));
            }
          },
          count => DebugService.VertexShaderCount = count);

  private static ReferenceCountCacheDictionary<string, CachedShader>
      fragmentShaderCache_ = new(
          src => new(CreateAndCompileShader_(src, ShaderType.FragmentShader),
                     GlUtil.CurrentState),
          (_, shader) => {
            var id = shader.Id;
            if (id != UNDEFINED_ID) {
              GlUtil.RunOrEnqueueGlDeletion(
                  shader.OwnerState,
                  () => GL.DeleteShader(id));
            }
          },
          count => DebugService.FragmentShaderCount = count);

  private static
      ReferenceCountCacheDictionary<(string vertexSrc, string fragmentSrc),
          CachedShaderProgram> programCache_ =
          new(vertexAndFragmentSrc => {
                var (vertexSrc, fragmentSrc) = vertexAndFragmentSrc;
                if (GlShaderBinaryCache.TryLoadProgram(
                        vertexSrc,
                        fragmentSrc,
                        out var cachedProgramId)) {
                  return new CachedShaderProgram {
                      OwnerState = GlUtil.CurrentState,
                      ProgramId = cachedProgramId,
                      VertexShaderId = UNDEFINED_ID,
                      FragmentShaderId = UNDEFINED_ID,
                      VertexShaderSource = vertexSrc,
                      FragmentShaderSource = fragmentSrc,
                      IsLinkChecked = true,
                      NeedsBinarySave = false,
                  };
                }

                var vertexShader =
                    vertexShaderCache_.GetAndIncrement(
                        vertexSrc);
                var fragmentShader =
                    fragmentShaderCache_.GetAndIncrement(
                        fragmentSrc);

                var programId = GL.CreateProgram();
                if (GlShaderBinaryCache.IsEnabled) {
                  GL.ProgramParameter(
                      programId,
                      ProgramParameterName.ProgramBinaryRetrievableHint,
                      1);
                }

                GL.AttachShader(programId, vertexShader.Id);
                GL.AttachShader(programId, fragmentShader.Id);
                GL.LinkProgram(programId);

                return new CachedShaderProgram {
                    OwnerState = GlUtil.CurrentState,
                    ProgramId = programId,
                    VertexShaderId = vertexShader.Id,
                    FragmentShaderId = fragmentShader.Id,
                    VertexShaderSource = vertexSrc,
                    FragmentShaderSource = fragmentSrc,
                    NeedsBinarySave = GlShaderBinaryCache.IsEnabled,
                };
              },
              (vertexAndFragmentSrc, cachedShaderProgram) => {
                var programId = cachedShaderProgram.ProgramId;
                GlUtil.RunOrEnqueueGlDeletion(
                    cachedShaderProgram.OwnerState,
                    () => GL.DeleteProgram(programId));

                var (vertexSrc, fragmentSrc) = vertexAndFragmentSrc;
                if (cachedShaderProgram.VertexShaderId != UNDEFINED_ID) {
                  vertexShaderCache_.DecrementAndMaybeDispose(vertexSrc);
                }
                if (cachedShaderProgram.FragmentShaderId != UNDEFINED_ID) {
                  fragmentShaderCache_.DecrementAndMaybeDispose(fragmentSrc);
                }
              },
              count => DebugService.ProgramCount = count);

  private const int UNDEFINED_ID = -1;

  public static GlShaderProgram FromShaders(string vertexShaderSrc,
                                            string fragmentShaderSrc)
    => new(vertexShaderSrc, fragmentShaderSrc);

  private GlShaderProgram(string vertexShaderSrc,
                          string fragmentShaderSrc) {
    this.cachedShaderProgram_ =
        programCache_.GetAndIncrement((vertexShaderSrc, fragmentShaderSrc));
  }

  ~GlShaderProgram() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() {
    if (this.isDisposed_) {
      return;
    }

    this.isDisposed_ = true;

    // TODO: How on earth is this possible???
    if (this.cachedShaderProgram_ == null) {
      return;
    }

    programCache_.DecrementAndMaybeDispose(
        (this.VertexShaderSource, this.FragmentShaderSource));
  }

  private static int CreateAndCompileShader_(string src,
                                             ShaderType shaderType) {
    var shaderId = GL.CreateShader(shaderType);
    GL.ShaderSource(shaderId, 1, [src], (int[]) null);
    GL.CompileShader(shaderId);

    return shaderId;
  }

  public void AssertShadersCompiled() {
    if (this.cachedShaderProgram_.VertexShaderId != UNDEFINED_ID) {
      AssertShaderCompiled_(this.cachedShaderProgram_.VertexShaderId);
    }
    if (this.cachedShaderProgram_.FragmentShaderId != UNDEFINED_ID) {
      AssertShaderCompiled_(this.cachedShaderProgram_.FragmentShaderId);
    }
  }

  private static void AssertShaderCompiled_(int shaderId) {
    if (ASSERT_COMPILATION) {
      GL.GetShader(shaderId,
                   ShaderParameter.CompileStatus,
                   out var compileStatus);

      if (compileStatus == 0) {
        var errorSb = new StringBuilder("Failed to compile shader: ");

        GL.GetShader(shaderId,
                     ShaderParameter.InfoLogLength,
                     out var infoLogLength);
        GL.GetShaderInfoLog(
            shaderId,
            infoLogLength,
            out _,
            out var compileError);
        errorSb.Append(compileError);

        Asserts.Fail(errorSb.ToString());
      }
    }
  }

  public int ProgramId => this.cachedShaderProgram_.ProgramId;
  public override string ToString() => $"Program #{this.ProgramId}";

  public string VertexShaderSource
    => this.cachedShaderProgram_.VertexShaderSource;

  public string FragmentShaderSource
    => this.cachedShaderProgram_.FragmentShaderSource;

  public void EnsureLinked() {
    if (this.isDisposed_ || this.cachedShaderProgram_.IsLinkChecked) {
      return;
    }

    this.cachedShaderProgram_.IsLinkChecked = true;

    if (ASSERT_LINK) {
      GL.GetProgram(
          this.ProgramId,
          GetProgramParameterName.LinkStatus,
          out var linkStatus);

      if (linkStatus == 0) {
        var errorSb
            = new StringBuilder("Failed to link shader program: ");

        GL.GetProgram(
            this.ProgramId,
            GetProgramParameterName.InfoLogLength,
            out var infoLogLength);
        GL.GetProgramInfoLog(
            this.ProgramId,
            infoLogLength,
            out _,
            out var linkError);
        errorSb.Append(linkError);

        Asserts.Fail(errorSb.ToString());
      }
    }

    if (this.cachedShaderProgram_.NeedsBinarySave) {
      this.cachedShaderProgram_.NeedsBinarySave = false;
      GlShaderBinaryCache.TrySaveProgram(
          this.ProgramId,
          this.VertexShaderSource,
          this.FragmentShaderSource);
    }
  }

  public void Use() {
    if (this.isDisposed_) {
      return;
    }

    this.EnsureLinked();

    GlUtil.UseProgram(this.ProgramId);

    var dirtyUniforms = this.cachedShaderProgram_.DirtyUniforms;
    if (dirtyUniforms.Count > 0) {
      foreach (var uniform in dirtyUniforms) {
        uniform.PassValueToProgramIfDirty();
      }

      dirtyUniforms.Clear();
    }
  }

  private sealed class CachedShaderProgram {
    private readonly LazyDictionary<string, int> lazyUniforms_;
    private readonly Dictionary<string, BShaderUniform> cachedUniformsByName_ =
        new();

    public List<BShaderUniform> DirtyUniforms { get; } = new();

    public CachedShaderProgram() {
      this.lazyUniforms_ = new(uniformName
                                   => GL.GetUniformLocation(
                                       this.ProgramId,
                                       uniformName));
    }

    public GlState? OwnerState { get; init; }
    public bool IsLinkChecked { get; set; }
    public bool NeedsBinarySave { get; set; }
    public required int ProgramId { get; init; }
    public required int VertexShaderId { get; init; }
    public required int FragmentShaderId { get; init; }
    public required string VertexShaderSource { get; init; }
    public required string FragmentShaderSource { get; init; }

    public int GetUniformLocation(string uniformName)
      => this.lazyUniforms_[uniformName];

    public TUniform GetOrAddUniform<TUniform>(
        string name,
        Func<CachedShaderProgram, int, TUniform> factory)
        where TUniform : BShaderUniform {
      if (!this.cachedUniformsByName_.TryGetValue(name, out var uniform)) {
        this.cachedUniformsByName_[name] = uniform =
            factory(this, this.GetUniformLocation(name));
      }

      return Asserts.AsA<TUniform>(uniform);
    }
  }
}