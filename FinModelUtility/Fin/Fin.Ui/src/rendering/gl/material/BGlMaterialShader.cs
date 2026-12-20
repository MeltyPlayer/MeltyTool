using System.Numerics;

using fin.math;
using fin.math.floats;
using fin.model;
using fin.shaders.glsl;
using fin.shaders.glsl.source;
using fin.ui.rendering.gl.texture;


namespace fin.ui.rendering.gl.material;

public abstract class BGlMaterialShader<TMaterial> : IGlMaterialShader
    where TMaterial : IReadOnlyMaterial {
  private List<CachedTextureUniformData> cachedTextureUniformDatas_;

  private readonly IReadOnlyModel model_;
  private readonly IReadOnlyTextureTransformManager? textureTransformManager_;
  private readonly IReadOnlyTextureSwapManager
      textureSwapManager_;
  private readonly GlShaderProgram impl_;

  private IShaderUniform<Vector3> cameraPositionUniform_;
  private IShaderUniform<Matrix4x4> viewMatrixUniform_;

  private IShaderUniform<bool> hasSpecularUniform_;
  private IShaderUniform<float> shininessUniform_;

  private bool hasBeenUsed_;

  protected BGlMaterialShader(
      IReadOnlyModel model,
      IModelRequirements modelRequirements,
      TMaterial material,
      IReadOnlyTextureTransformManager? textureTransformManager,
      IReadOnlyTextureSwapManager textureSwapManager) {
    this.model_ = model;
    this.Material = material;
    this.textureTransformManager_ = textureTransformManager;
    this.textureSwapManager_ = textureSwapManager;

    this.cachedTextureUniformDatas_ = [with(material?.Textures.Count() ?? 0)];

    var shaderSource
        = this.GenerateShaderSource(model, modelRequirements, material!);
    this.impl_ = GlShaderProgram.FromShaders(
        shaderSource.VertexShaderSource,
        shaderSource.FragmentShaderSource);
  }

  ~BGlMaterialShader() => this.Dispose();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() {
    this.impl_?.Dispose();
    this.DisposeInternal();
  }

  protected abstract void DisposeInternal();

  protected virtual IShaderSourceGlsl GenerateShaderSource(
      IReadOnlyModel model,
      IModelRequirements modelRequirements,
      TMaterial material) => material.ToShaderSource(model, modelRequirements, true);

  protected abstract void Setup(TMaterial material,
                                GlShaderProgram shaderProgram);

  protected abstract void PassUniformsAndBindTextures(
      GlShaderProgram shaderProgram);

  public IReadOnlyMaterial? Material { get; }
  public IReadOnlyShaderProgram ShaderProgram => this.impl_;

  public void Use() {
    if (!this.hasBeenUsed_) {
      this.hasBeenUsed_ = true;

      this.impl_.AssertShadersCompiled();
      this.impl_.EnsureLinked();

      this.hasSpecularUniform_ = this.impl_.GetUniformBool(
          GlslConstants.UNIFORM_HAS_SPECULAR_NAME);
      this.shininessUniform_ = this.impl_.GetUniformFloat(
          GlslConstants.UNIFORM_SHININESS_NAME);

      this.cameraPositionUniform_ = this.impl_.GetUniformVec3(
          GlslConstants.UNIFORM_CAMERA_POSITION_NAME);
      this.viewMatrixUniform_ = this.impl_.GetUniformMat4(
          GlslConstants.UNIFORM_VIEW_MATRIX_NAME);

      this.Setup(((TMaterial) this.Material)!, this.impl_);
    }

    if (this.cameraPositionUniform_.IsValid) {
      this.cameraPositionUniform_.SetAndMaybeMarkDirty(Camera.Instance.Position);
    }

    if (this.viewMatrixUniform_.IsValid) {
      this.viewMatrixUniform_.SetAndMaybeMarkDirty(GlTransform.ViewMatrix);
    }

    var shininess = this.Material?.Shininess ?? 0;
    if (this.hasSpecularUniform_.IsValid) {
      this.hasSpecularUniform_.SetAndMaybeMarkDirty(!shininess.IsRoughly0());
    }

    if (this.shininessUniform_.IsValid) {
      this.shininessUniform_.SetAndMaybeMarkDirty(shininess);
    }

    foreach (var cachedTextureUniformData in
             this.cachedTextureUniformDatas_) {
      cachedTextureUniformData.BindTextureAndPassInUniforms();
    }

    this.PassUniformsAndBindTextures(this.impl_);

    this.impl_.Use();
  }

  protected void SetUpTexture(
      string textureName,
      int textureIndex,
      IReadOnlyTexture? finTexture,
      IGlTexture fallbackGlTexture)
    => this.cachedTextureUniformDatas_.Add(
        new CachedTextureUniformData(textureName,
                                     textureIndex,
                                     finTexture,
                                     fallbackGlTexture,
                                     this.model_.AnimationManager.Animations,
                                     this.textureTransformManager_,
                                     this.textureSwapManager_,
                                     this.impl_));
}