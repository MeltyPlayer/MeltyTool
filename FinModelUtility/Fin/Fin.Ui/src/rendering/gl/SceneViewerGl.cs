using System.Drawing;
using System.Numerics;

using fin.animation;
using fin.io.web;
using fin.math.rotations;
using fin.model;
using fin.model.skeleton;
using fin.scene;
using fin.scene.components;
using fin.services;
using fin.ui.rendering.gl.scene;
using fin.ui.rendering.gl.ubo;
using fin.ui.rendering.viewer;

namespace fin.ui.rendering.gl;

public sealed class SceneViewerGl : ISceneViewer, IRenderable {
  private InfiniteGridRenderer infiniteGridRenderer_ = new();
  private BackgroundRenderer backgroundRenderer_ = new();

  private ISceneInstance? scene_;
  private SceneRenderer? sceneRenderer_;
  private Vector3? sceneBoundsCenter_;
  private float sceneBoundsRadius_;

  private ISceneAreaInstance? singleArea_;
  private SceneNodeRenderer? customSkyboxRenderer_;
  private float customSkyboxRadius_;
  private SkyboxType customSkyboxType_;

  private ViewMatricesUbo? viewMatricesUbo_;

  private bool isDisposed_;

  ~SceneViewerGl() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() {
    if (this.isDisposed_) {
      return;
    }

    this.isDisposed_ = true;
    this.infiniteGridRenderer_.Dispose();
    this.backgroundRenderer_.Dispose();
    this.BackdropRenderer?.Dispose();
    this.viewMatricesUbo_?.Dispose();
    this.viewMatricesUbo_ = null;
    this.customSkyboxRenderer_?.Dispose();
    this.customSkyboxRenderer_ = null;
    this.scene_?.Dispose();
    this.scene_ = null;
    this.sceneRenderer_?.Dispose();
    this.sceneRenderer_ = null;
  }

  public bool UseRenderGraph { get; set; } = true;

  public ISceneInstance? Scene {
    get => this.scene_;
    set {
      this.sceneRenderer_?.Dispose();
      this.customSkyboxRenderer_?.Dispose();
      this.customSkyboxRenderer_ = null;

      if (value == null) {
        this.scene_ = null;
        this.sceneRenderer_ = null;
        this.singleArea_ = null;
        this.customSkyboxRenderer_ = null;
        this.sceneBoundsCenter_ = null;
        this.sceneBoundsRadius_ = 0;
        this.customSkyboxRadius_ = 0;
        this.backgroundRenderer_.BackgroundImage = null;
        this.ViewerScale = 1;
      } else {
        this.scene_ = value;

        this.sceneRenderer_
            = new SceneRenderer(this.scene_, this.UseRenderGraph);

        var areas = this.scene_?.Areas;
        this.singleArea_ = areas is { Count: 1 } ? areas[0] : null;

        var skyboxObject = this.singleArea_?.CustomSkyboxObject;
        this.customSkyboxRenderer_
            = skyboxObject is { } customSkyboxObject
                ? new SceneNodeRenderer(customSkyboxObject)
            : null;
        this.customSkyboxRadius_ = skyboxObject != null
            ? ComputeCustomSkyboxRadius_(skyboxObject)
            : 0;
        this.customSkyboxType_ = this.singleArea_?.CustomSkyboxType ??
                                 SkyboxType.UNDEFINED;

        this.UpdateSceneBounds_(this.scene_!);

        var singleAreaDefinition = this.singleArea_?.Definition;
        this.backgroundRenderer_.BackgroundImage
            = singleAreaDefinition?.BackgroundImage;
        this.backgroundRenderer_.BackgroundImageScale
            = singleAreaDefinition?.BackgroundImageScale ?? 1;
      }
    }
  }

  public IAnimatableModel? FirstSceneModel
    => this.Scene?.EnumerateAllNonSkyboxAnimatableModels().FirstOrDefault();

  public IAnimationPlaybackManager? AnimationPlaybackManager
    => this.FirstSceneModel?.AnimationPlaybackManager;

  public IReadOnlyModelAnimation? Animation {
    get => this.FirstSceneModel?.Animation;
    set {
      if (this.FirstSceneModel == null) {
        return;
      }

      this.FirstSceneModel.Animation = value;
    }
  }

  public Camera Camera { get; } =
    Camera.NewLookingAt(0, 0, 0, 45, -10, 1.5f);

  public bool UseOrthoCamera { get; set; } = false;

  public float FovY => 30;

  public int Width { get; set; }
  public int Height { get; set; }

  public float ViewerScale { get; set; } = 1;
  public float GlobalScale { get; set; } = 1;
  
  public float NearPlane { get; set; }
  public float FarPlane { get; set; }
  
  public bool ShowGrid { get; set; }
  public IOrthoRenderable? BackdropRenderer { get; set; } = new SkyboxRenderer();

  public void Render() {
    GlUtil.MarkStartOfFrame();

    this.singleArea_?.CustomSkyboxObject?.Tick();
    this.Scene?.Tick();

    var width = this.Width;
    var height = this.Height;
    GlUtil.SetViewport(new Rectangle(0, 0, width, height));

    // Dynamically update the near/far planes to tightly wrap the visible scene.
    float glNearPlane;
    float glFarPlane;
    if (this.sceneBoundsCenter_ is { } rawCenter &&
        this.sceneBoundsRadius_ > 0) {
      var totalScale = this.GlobalScale * this.ViewerScale;
      var worldCenter = rawCenter * totalScale;
      var worldRadius = this.sceneBoundsRadius_ * totalScale;

      var distToCenter = Vector3.Distance(this.Camera.Position, worldCenter);
      var minNear = Math.Clamp(worldRadius * 0.002f, 1e-4f, 0.02f);
      var sceneFar = distToCenter + worldRadius * 1.1f;

      // Keep the near plane close to the camera so animated/off-center geometry
      // isn't clipped early, while bounding far/near ratio to preserve depth precision.
      var maxNearFromRatio = sceneFar * (OpenGlFeatureService.UseReversedDepthBuffer
          ? 2e-4f
          : 1e-3f);
      var maxNearFromSurface = distToCenter > worldRadius
          ? (distToCenter - worldRadius) * 0.25f
          : minNear;

      glNearPlane = MathF.Max(
          minNear,
          MathF.Min(maxNearFromRatio, maxNearFromSurface));
      glFarPlane = MathF.Max(glNearPlane * 2f, sceneFar);
    } else {
      glNearPlane = this.NearPlane;
      glFarPlane = this.FarPlane;

      var distanceFromOrigin = this.Camera.Position.Length();
      var maxDistance = 10;
      if (distanceFromOrigin > maxDistance) {
        glNearPlane += distanceFromOrigin - maxDistance;
        glFarPlane += distanceFromOrigin - maxDistance;
      }
    }

    if (this.customSkyboxRadius_ > 0) {
      var skyboxScale = this.GetSkyboxScale_();
      var skyboxDistanceFromCamera = this.customSkyboxType_ switch {
          SkyboxType.ATTACH_TO_CAMERA_XY => MathF.Abs(this.Camera.Position.Z),
          SkyboxType.ORIGIN              => this.Camera.Position.Length(),
          _                              => 0f,
      };
      glFarPlane = MathF.Max(
          glFarPlane,
          (skyboxDistanceFromCamera +
           this.customSkyboxRadius_ * skyboxScale) *
          1.1f);
    }

    if (this.ShowGrid) {
      glFarPlane = MathF.Max(glFarPlane, ViewerConstants.FOG_END);
    }
    {

      this.BackdropRenderer?.ViewportWidth = width;
      this.BackdropRenderer?.ViewportHeight = height;

      this.sceneRenderer_?.Scale = this.GlobalScale * this.ViewerScale;
      this.sceneRenderer_?.NearPlane = glNearPlane;
      this.sceneRenderer_?.FarPlane = glFarPlane;

      var skyboxRenderer = this.BackdropRenderer as ISkyboxRenderer;
      skyboxRenderer?.NearPlane
          = this.infiniteGridRenderer_.NearPlane = glNearPlane;
      skyboxRenderer?.FarPlane
          = this.infiniteGridRenderer_.FarPlane = glFarPlane;
    }

    var singleAreaDefinition = this.singleArea_?.Definition;
    if (singleAreaDefinition?.BackgroundColor != null) {
      GlUtil.SetClearColor(singleAreaDefinition.BackgroundColor.Value);
    }

    GlUtil.ClearColorAndDepth();

    {
      GlTransform.MatrixMode(TransformMatrixMode.PROJECTION);
      GlTransform.LoadIdentity();

      if (!this.UseOrthoCamera) {
        GlTransform.Perspective(this.FovY,
                                1.0 * width / height,
                                glNearPlane,
                                glFarPlane);
      } else {
        GlTransform.Ortho2d(-1,
                            1,
                            -1,
                            1,
                            glNearPlane,
                            glFarPlane);
      }
    }

    {
      GlTransform.MatrixMode(TransformMatrixMode.VIEW);
      GlTransform.LoadIdentity();
      GlTransform.LookAt(this.Camera.Position,
                         this.Camera.Position + this.Camera.Normal,
                         this.Camera.Up);
    }

    if (this.viewMatricesUbo_ == null) {
      this.viewMatricesUbo_ = new();
    }
    this.viewMatricesUbo_.UpdateData();
    this.viewMatricesUbo_.Bind();

    this.RenderSkybox_();
    this.viewMatricesUbo_.Bind();
    this.RenderScene_();

    GlUtil.MarkEndOfFrame();
  }

  private void RenderSkybox_() {
    var width = this.Width;
    var height = this.Height;

    var hWidth = width / 2f;
    var hHeight = height / 2f;

    {
      GlTransform.MatrixMode(TransformMatrixMode.MODEL);
      GlTransform.LoadIdentity();

      if (this.backgroundRenderer_.IsValid) {
        GlTransform.Ortho2d(0, width, height, 0);
        GlTransform.Translate(hWidth, hHeight, 0);
        GlTransform.Scale(hWidth, hHeight, 1);

        this.backgroundRenderer_.AspectRatio = hWidth / hHeight;
        this.backgroundRenderer_.Render();
      } else if (this.customSkyboxRenderer_ != null) {
        switch (this.customSkyboxType_) {
          case SkyboxType.ATTACH_TO_CAMERA_XYZ: {
            GlTransform.Translate(this.Camera.Position);
            break;
          }
          case SkyboxType.ATTACH_TO_CAMERA_XY: {
            GlTransform.Translate(this.Camera.Position with {
                Z = 0,
            });
            break;
          }
        }

        GlTransform.Scale(this.GetSkyboxScale_());
        this.customSkyboxRenderer_.Render();
      } else {
        this.BackdropRenderer?.Render();
      }
    }

    if (this.ShowGrid) {
      GlTransform.LoadIdentity();
      GlTransform.Ortho2d(0, width, height, 0);
      GlTransform.Translate(hWidth, hHeight, 0);
      GlTransform.Scale(hWidth, hHeight, 1);

      this.infiniteGridRenderer_.Render();
    }
  }

  private float GetSkyboxScale_()
    => this.customSkyboxType_ is SkyboxType.ATTACH_TO_CAMERA_XYZ
        ? this.GlobalScale
        : this.GlobalScale * this.ViewerScale;

  private void RenderScene_() {
    GlTransform.MatrixMode(TransformMatrixMode.MODEL);
    GlTransform.LoadIdentity();
    GlTransform.Scale(this.GlobalScale * this.ViewerScale);
    GlTransform.Rotate(90, 1, 0, 0);

    try {
      this.sceneRenderer_?.Render();
    } catch (Exception e) {
      ExceptionService.HandleException(e,
                                       new RenderFileBundleExceptionContext(
                                           this.Scene!.Definition.FileBundle));
      this.sceneRenderer_ = null;
    }
  }

  private void UpdateSceneBounds_(ISceneInstance scene) {
    var minX = float.MaxValue;
    var minY = float.MaxValue;
    var minZ = float.MaxValue;
    var maxX = float.MinValue;
    var maxY = float.MinValue;
    var maxZ = float.MinValue;
    var anyPoints = false;

    foreach (var node in scene.EnumerateAllNodes()) {
      var nodeMatrix = node.Transform.WorldMatrix;
      foreach (var animatableModel in node.EnumerateAllAnimatableModelsInSelf()) {
        anyPoints |= FactorModelIntoBounds_(
            animatableModel.Model,
            animatableModel.BoneTransformManager,
            nodeMatrix,
            ref minX,
            ref minY,
            ref minZ,
            ref maxX,
            ref maxY,
            ref maxZ);
      }
    }

    if (!anyPoints) {
      this.sceneBoundsCenter_ = null;
      this.sceneBoundsRadius_ = 0;
      return;
    }

    var rawCenter = new Vector3((minX + maxX) * 0.5f,
                                (minY + maxY) * 0.5f,
                                (minZ + maxZ) * 0.5f);
    var dimensions = new Vector3(maxX - minX, maxY - minY, maxZ - minZ);
    var sceneRotation = Matrix4x4.CreateRotationX(90 * FinTrig.DEG_2_RAD);

    this.sceneBoundsCenter_ = Vector3.Transform(rawCenter, sceneRotation);
    this.sceneBoundsRadius_ = dimensions.Length() * 0.5f;
  }

  private static float ComputeCustomSkyboxRadius_(
      ISceneNodeInstance customSkyboxObject) {
    var maxRadiusSq = 0f;
    foreach (var node in customSkyboxObject.EnumerateSelfAndDescendants()) {
      var nodeMatrix = node.Transform.WorldMatrix;
      foreach (var animatableModel in node.EnumerateAllAnimatableModelsInSelf()) {
        var btm = animatableModel.BoneTransformManager;
        foreach (var vertex in animatableModel.Model.Skin.Vertices) {
          btm.ProjectVertexPosition(vertex, out var position);
          var worldPos = Vector3.Transform(position, nodeMatrix);
          maxRadiusSq = MathF.Max(maxRadiusSq, worldPos.LengthSquared());
        }
      }
    }

    return MathF.Sqrt(maxRadiusSq);
  }

  private static bool FactorModelIntoBounds_(
      IReadOnlyModel model,
      IReadOnlyBoneTransformManager boneTransformManager,
      in Matrix4x4 nodeMatrix,
      ref float minX,
      ref float minY,
      ref float minZ,
      ref float maxX,
      ref float maxY,
      ref float maxZ) {
    var anyPoints = false;
    foreach (var vertex in model.Skin.Vertices) {
      anyPoints = true;
      boneTransformManager.ProjectVertexPosition(vertex, out var position);
      var worldPos = Vector3.Transform(position, nodeMatrix);

      minX = MathF.Min(minX, worldPos.X);
      maxX = MathF.Max(maxX, worldPos.X);
      minY = MathF.Min(minY, worldPos.Y);
      maxY = MathF.Max(maxY, worldPos.Y);
      minZ = MathF.Min(minZ, worldPos.Z);
      maxZ = MathF.Max(maxZ, worldPos.Z);
    }

    if (!anyPoints) {
      var boneQueue = new Queue<IReadOnlyBone>();
      boneQueue.Enqueue(model.Skeleton.Root);

      while (boneQueue.Count > 0) {
        anyPoints = true;
        var bone = boneQueue.Dequeue();
        var xyz = new Vector3();
        boneTransformManager.ProjectPosition(bone, ref xyz);
        var worldPos = Vector3.Transform(xyz, nodeMatrix);

        minX = MathF.Min(minX, worldPos.X);
        maxX = MathF.Max(maxX, worldPos.X);
        minY = MathF.Min(minY, worldPos.Y);
        maxY = MathF.Max(maxY, worldPos.Y);
        minZ = MathF.Min(minZ, worldPos.Z);
        maxZ = MathF.Max(maxZ, worldPos.Z);

        foreach (var child in bone.Children) {
          boneQueue.Enqueue(child);
        }
      }
    }

    return anyPoints;
  }
}