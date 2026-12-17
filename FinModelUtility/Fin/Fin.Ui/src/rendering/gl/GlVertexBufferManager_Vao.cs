using System.Numerics;

using fin.data.indexable;
using fin.math.matrix.four;
using fin.model;
using fin.model.skeleton;
using fin.shaders.glsl;

using OpenTK.Graphics.OpenGL4;

namespace fin.ui.rendering.gl;

public sealed partial class GlVertexBufferManager {
  private sealed class VertexArrayObject : IDisposable {
    private readonly IReadOnlyModel model_;
    private readonly IModelRequirements modelRequirements_;
    private readonly BufferUsageHint bufferType_;
    private readonly IReadOnlySet<IReadOnlyBone> unbakedBones_;

    private const int POSITION_SIZE_ = 3;
    private const int NORMAL_SIZE_ = 3;
    private const int TANGENT_SIZE_ = 4;
    private const int BONE_ID_SIZE = 4;
    private const int BONE_WEIGHT_SIZE = 4;
    private const int UV_SIZE_ = 2;
    private const int COLOR_SIZE_ = 4;

    private readonly IReadOnlyList<IReadOnlyVertex> vertices_;
    private readonly IReadOnlyVertexSoa vertexSoa_;

    private readonly GlState? ownerState_ = GlUtil.CurrentState;
    private bool isDisposed_;
    private int vaoId_;

    private int[] vboIds_;

    private readonly Vector3[] positionData_;
    private readonly Vector3[]? normalData_;
    private readonly Vector4[]? tangentData_;
    private readonly int[]? boneIdsData_;
    private readonly float[]? boneWeightsData_;

    private readonly float[][]? uvData_;
    private readonly float[][]? colorData_;

    public VertexArrayObject(IReadOnlyModel model,
                             IModelRequirements modelRequirements,
                             BufferUsageHint bufferType,
                             bool hasBoneTransformManager) {
      this.model_ = model;
      this.modelRequirements_ = modelRequirements;
      this.bufferType_ = bufferType;
      this.unbakedBones_
          = GetUnbakedBoneSpaceBones(model, hasBoneTransformManager);

      this.vertices_ = model.Skin.Vertices;
      this.vertexSoa_ = model.Skin.VertexSoa;

      var vboCount = 1;
      this.positionData_ = new Vector3[this.vertices_.Count];

      if (modelRequirements.HasNormals) {
        vboCount++;
        this.normalData_ = new Vector3[this.vertices_.Count];
      }

      if (modelRequirements.HasTangents) {
        vboCount++;
        this.tangentData_ = new Vector4[this.vertices_.Count];
      }

      var numBones = modelRequirements.NumBones;
      if (numBones > 0) {
        vboCount += 2;
        this.boneIdsData_ = new int[numBones * this.vertices_.Count];
        this.boneWeightsData_ = new float[numBones * this.vertices_.Count];
      }

      var numUvs = modelRequirements.NumUvs;
      if (numUvs > 0) {
        vboCount += (int) numUvs;
        this.uvData_ = new float[numUvs][];
        for (var i = 0; i < this.uvData_.Length; ++i) {
          this.uvData_[i] = new float[UV_SIZE_ * this.vertices_.Count];
        }
      }

      var numColors = modelRequirements.NumColors;
      if (numColors > 0) {
        vboCount += (int) numColors;
        this.colorData_ = new float[numColors][];
        for (var i = 0; i < this.colorData_.Length; ++i) {
          var colorData = this.colorData_[i] =
              new float[COLOR_SIZE_ * this.vertices_.Count];
          for (var c = 0; c < colorData.Length; ++c) {
            colorData[c] = 1;
          }
        }
      }

      GL.GenVertexArrays(1, out this.vaoId_);
      this.vboIds_ = new int[vboCount];
      GL.GenBuffers(this.vboIds_.Length, this.vboIds_);

      this.UpdateBuffer();
    }

    ~VertexArrayObject() => this.ReleaseUnmanagedResources_();

    public void Dispose() {
      this.ReleaseUnmanagedResources_();
      GC.SuppressFinalize(this);
    }

    private void ReleaseUnmanagedResources_() {
      if (this.isDisposed_) {
        return;
      }

      this.isDisposed_ = true;
      var vaoId = this.vaoId_;
      var vboIds = this.vboIds_;
      GlUtil.RunOrEnqueueGlDeletion(this.ownerState_, () => {
        GL.DeleteVertexArrays(1, ref vaoId);
        GL.DeleteBuffers(vboIds.Length, vboIds);
      });
    }

    public int VaoId => this.vaoId_;

    private bool ShouldSkipBake_(IReadOnlyVertex vertex)
      => this.unbakedBones_.Count > 0 &&
         vertex.BoneWeights?.Weights is [{ Bone: var bone }] &&
         this.unbakedBones_.Contains(bone);

    public void UpdateBuffer() {
      var boneTransformManager = new BoneTransformManager();
      boneTransformManager.CalculateStaticMatricesForRendering(this.model_);

      if (!this.modelRequirements_.HasNormals) {
        for (var i = 0; i < this.vertices_.Count; ++i) {
          var vertex = this.vertices_[i];

          Vector3 position;
          if (this.ShouldSkipBake_(vertex)) {
            position = this.vertexSoa_.LocalPositions[i];
          } else {
            boneTransformManager.ProjectVertexPosition(
                vertex,
                out position);
          }

          this.positionData_[i] = position;
        }
      } else if (!this.modelRequirements_.HasTangents) {
        var localNormals = this.vertexSoa_.LocalNormals;
        for (var i = 0; i < this.vertices_.Count; ++i) {
          var vertex = this.vertices_[i];

          Vector3 position, normal;
          if (this.ShouldSkipBake_(vertex)) {
            position = this.vertexSoa_.LocalPositions[i];
            if (localNormals == null ||
                !localNormals.TryGetValue(i, out normal)) {
              normal = default;
            }
          } else {
            boneTransformManager.ProjectVertexPositionNormal(
                vertex,
                out position,
                out normal);
          }

          this.positionData_[i] = position;
          this.normalData_![i] = normal;
        }
      } else {
        var localNormals = this.vertexSoa_.LocalNormals;
        var localTangents = this.vertexSoa_.LocalTangents;
        for (var i = 0; i < this.vertices_.Count; ++i) {
          var vertex = this.vertices_[i];

          Vector3 position, normal;
          Vector4 tangent;
          if (this.ShouldSkipBake_(vertex)) {
            position = this.vertexSoa_.LocalPositions[i];
            if (localNormals == null ||
                !localNormals.TryGetValue(i, out normal)) {
              normal = default;
            }
            if (localTangents == null ||
                !localTangents.TryGetValue(i, out tangent)) {
              tangent = default;
            }
          } else {
            boneTransformManager.ProjectVertexPositionNormalTangent(
                vertex,
                out position,
                out normal,
                out tangent);
          }

          this.positionData_[i] = position;
          this.normalData_![i] = normal;
          this.tangentData_![i] = tangent;
        }
      }

      this.PopulateNonPositionData_(out var numBones);
      this.PassInData_(numBones);
    }

    public void UpdateBuffer(IReadOnlyMorphTarget morphTarget) {
      var boneTransformManager = new BoneTransformManager();
      boneTransformManager.CalculateStaticMatricesForRendering(this.model_);

      var positionMorphs = morphTarget.PositionMorphs;
      var normalMorphs = morphTarget.NormalMorphs;

      if (!this.modelRequirements_.HasNormals) {
        for (var i = 0; i < this.vertices_.Count; ++i) {
          var vertex = this.vertices_[i];

          if (!positionMorphs.TryGetValue(vertex, out var position)) {
            position = this.vertexSoa_.LocalPositions[i];
          }

          var finTransformMatrix = this.ShouldSkipBake_(vertex)
              ? null
              : boneTransformManager.GetTransformMatrix(vertex);
          if (finTransformMatrix != null) {
            var transformMatrix = finTransformMatrix.Impl;
            ProjectionUtil.ProjectPosition(transformMatrix, ref position);
          }

          this.positionData_[i] = position;
        }
      } else {
        var localNormals = this.vertexSoa_.LocalNormals;
        for (var i = 0; i < this.vertices_.Count; ++i) {
          var vertex = this.vertices_[i];

          if (!positionMorphs.TryGetValue(vertex, out var position)) {
            position = this.vertexSoa_.LocalPositions[i];
          }
          if (!normalMorphs.TryGetValue(vertex, out var normal)) {
            if (localNormals == null ||
                !localNormals.TryGetValue(i, out normal)) {
              normal = default;
            }
          }

          var finTransformMatrix = this.ShouldSkipBake_(vertex)
              ? null
              : boneTransformManager.GetTransformMatrix(vertex);
          if (finTransformMatrix != null) {
            var transformMatrix = finTransformMatrix.Impl;
            ProjectionUtil.ProjectPosition(transformMatrix, ref position);
            ProjectionUtil.ProjectNormal(transformMatrix, ref normal);
          }

          this.positionData_[i] = position;
          this.normalData_[i] = normal;

          // TODO: Support tangent morphs...
        }
      }

      this.PopulateNonPositionData_(out var numBones);
      this.PassInData_(numBones);
    }

    public void UpdateBuffer(
      IReadOnlyMorphTarget fromMorphTarget,
      IReadOnlyMorphTarget toMorphTarget,
      float fraction) {
      var boneTransformManager = new BoneTransformManager();
      boneTransformManager.CalculateStaticMatricesForRendering(this.model_);

      var fromPositionMorphs = fromMorphTarget.PositionMorphs;
      var fromNormalMorphs = fromMorphTarget.NormalMorphs;

      var toPositionMorphs = toMorphTarget.PositionMorphs;
      var toNormalMorphs = toMorphTarget.NormalMorphs;

      if (!this.modelRequirements_.HasNormals) {
        for (var i = 0; i < this.vertices_.Count; ++i) {
          var vertex = this.vertices_[i];

          if (!fromPositionMorphs.TryGetValue(vertex, out var fromPosition)) {
            fromPosition = this.vertexSoa_.LocalPositions[i];
          }
          if (!toPositionMorphs.TryGetValue(vertex, out var toPosition)) {
            toPosition = this.vertexSoa_.LocalPositions[i];
          }

          var finTransformMatrix = this.ShouldSkipBake_(vertex)
              ? null
              : boneTransformManager.GetTransformMatrix(vertex);
          if (finTransformMatrix != null) {
            var transformMatrix = finTransformMatrix.Impl;
            ProjectionUtil.ProjectPosition(transformMatrix, ref fromPosition);
            ProjectionUtil.ProjectPosition(transformMatrix, ref toPosition);
          }

          this.positionData_[i] = Vector3.Lerp(fromPosition, toPosition, fraction);
        }
      } else {
        var localNormals = this.vertexSoa_.LocalNormals;
        for (var i = 0; i < this.vertices_.Count; ++i) {
          var vertex = this.vertices_[i];

          if (!fromPositionMorphs.TryGetValue(vertex, out var fromPosition)) {
            fromPosition = this.vertexSoa_.LocalPositions[i];
          }
          if (!toPositionMorphs.TryGetValue(vertex, out var toPosition)) {
            toPosition = this.vertexSoa_.LocalPositions[i];
          }
          
          if (!fromNormalMorphs.TryGetValue(vertex, out var fromNormal)) {
            if (localNormals == null ||
                !localNormals.TryGetValue(i, out fromNormal)) {
              fromNormal = default;
            }
          }
          if (!toNormalMorphs.TryGetValue(vertex, out var toNormal)) {
            if (localNormals == null ||
                !localNormals.TryGetValue(i, out toNormal)) {
              toNormal = default;
            }
          }

          var finTransformMatrix = this.ShouldSkipBake_(vertex)
              ? null
              : boneTransformManager.GetTransformMatrix(vertex);
          if (finTransformMatrix != null) {
            var transformMatrix = finTransformMatrix.Impl;
            ProjectionUtil.ProjectPosition(transformMatrix, ref fromPosition);
            ProjectionUtil.ProjectPosition(transformMatrix, ref toPosition);
            ProjectionUtil.ProjectNormal(transformMatrix, ref fromNormal);
            ProjectionUtil.ProjectNormal(transformMatrix, ref toNormal);
          }

          this.positionData_[i] = Vector3.Lerp(fromPosition, toPosition, fraction);
          this.normalData_[i]
            = Vector3.Normalize(Vector3.Lerp(fromNormal, toNormal, fraction));

          // TODO: Support tangent morphs...
        }
      }

      this.PopulateNonPositionData_(out var numBones);
      this.PassInData_(numBones);
    }

    private void PopulateNonPositionData_(out int numBones) {
      numBones = (int) this.modelRequirements_.NumBones;
      if (numBones > 0) {
        var usedBoneIndexMap = this.model_.Skin.BonesUsedByVertices
                                   .Select((bone, index) => (index, bone))
                                   .ToDictionary(
                                       pair => pair.bone,
                                       pair => pair.index);

        var soaBoneWeights = this.vertexSoa_.BoneWeights;
        for (var i = 0; i < this.vertices_.Count; ++i) {
          IReadOnlyBoneWeights? bw = null;
          soaBoneWeights?.TryGetValue(i, out bw);

          if ((bw?.Weights.Count ?? 0) == 0) {
            this.boneIdsData_![numBones * i] = 0;
            this.boneWeightsData_![numBones * i] = 1;

            for (var b = 1; b < numBones; ++b) {
              this.boneIdsData_[numBones * i + b] = 0;
              this.boneWeightsData_[numBones * i + b] = 0;
            }
          } else {
            var boneWeights = bw!.Weights;
            for (var b = 0; b < numBones; ++b) {
              int boneIndex;
              float weight;

              if (b < boneWeights.Count) {
                var boneWeight = boneWeights[b];
                boneIndex = 1 + usedBoneIndexMap[boneWeight.Bone];
                weight = boneWeight.Weight;
              } else {
                boneIndex = 0;
                weight = 0;
              }

              this.boneIdsData_![numBones * i + b] = boneIndex;
              this.boneWeightsData_![numBones * i + b] = weight;
            }
          }
        }
      }

      var soaUvs = this.vertexSoa_.Uvs;
      if (this.uvData_ != null && soaUvs != null) {
        for (var u = 0; u < this.uvData_.Length; ++u) {
          var channel = u < soaUvs.Count ? soaUvs[u] : null;
          if (channel == null) {
            continue;
          }

          var uvData = this.uvData_[u];
          foreach (var (i, uv) in channel.GetIndexedValues()) {
            var uvOffset = UV_SIZE_ * i;
            uvData[uvOffset + 0] = uv.X;
            uvData[uvOffset + 1] = uv.Y;
          }
        }
      }

      var soaColors = this.vertexSoa_.Colors;
      if (this.colorData_ != null && soaColors != null) {
        for (var c = 0; c < this.colorData_.Length; ++c) {
          var channel = c < soaColors.Count ? soaColors[c] : null;
          if (channel == null) {
            continue;
          }

          var colorData = this.colorData_[c];
          foreach (var (i, color) in channel.GetIndexedValues()) {
            var colorOffset = COLOR_SIZE_ * i;
            colorData[colorOffset + 0] = color.Rf;
            colorData[colorOffset + 1] = color.Gf;
            colorData[colorOffset + 2] = color.Bf;
            colorData[colorOffset + 3] = color.Af;
          }
        }
      }
    }

    private void PassInData_(int numBones) {
      GlUtil.BindVao(this.vaoId_);

      var vboIndex = 0;
      var vertexAttribIndex = 0;

      // Position
      var vertexAttribPosition = vertexAttribIndex++;
      GL.BindBuffer(BufferTarget.ArrayBuffer, this.vboIds_[vboIndex++]);
      GL.BufferData(BufferTarget.ArrayBuffer,
                    new IntPtr(sizeof(float) *
                               POSITION_SIZE_ *
                               this.positionData_.Length),
                    this.positionData_,
                    this.bufferType_);
      GL.EnableVertexAttribArray(vertexAttribPosition);
      GL.VertexAttribPointer(
          vertexAttribPosition,
          POSITION_SIZE_,
          VertexAttribPointerType.Float,
          false,
          0,
          0);

      // Normal
      if (this.normalData_ != null) {
        var vertexAttribNormal = vertexAttribIndex++;
        GL.BindBuffer(BufferTarget.ArrayBuffer, this.vboIds_[vboIndex++]);
        GL.BufferData(BufferTarget.ArrayBuffer,
                      new IntPtr(sizeof(float) *
                                 NORMAL_SIZE_ *
                                 this.normalData_.Length),
                      this.normalData_,
                      this.bufferType_);
        GL.EnableVertexAttribArray(vertexAttribNormal);
        GL.VertexAttribPointer(
            vertexAttribNormal,
            NORMAL_SIZE_,
            VertexAttribPointerType.Float,
            false,
            0,
            0);
      }

      // Tangent
      if (this.tangentData_ != null) {
        var vertexAttribTangent = vertexAttribIndex++;
        GL.BindBuffer(BufferTarget.ArrayBuffer, this.vboIds_[vboIndex++]);
        GL.BufferData(BufferTarget.ArrayBuffer,
                      new IntPtr(sizeof(float) *
                                 TANGENT_SIZE_ *
                                 this.tangentData_.Length),
                      this.tangentData_,
                      this.bufferType_);
        GL.EnableVertexAttribArray(vertexAttribTangent);
        GL.VertexAttribPointer(
            vertexAttribTangent,
            TANGENT_SIZE_,
            VertexAttribPointerType.Float,
            false,
            0,
            0);
      }

      if (numBones > 0) {
        // Bone ids
        GL.BindBuffer(BufferTarget.ArrayBuffer, this.vboIds_[vboIndex++]);
        GL.BufferData(BufferTarget.ArrayBuffer,
                      new IntPtr(sizeof(int) *
                                 this.boneIdsData_.Length),
                      this.boneIdsData_,
                      this.bufferType_);
        for (var offset = 0; offset < numBones; offset += 4) {
          var chunkSize = Math.Min(4, numBones - offset);
          var vertexAttribBoneIds = vertexAttribIndex++;
          GL.EnableVertexAttribArray(vertexAttribBoneIds);
          GL.VertexAttribIPointer(
              vertexAttribBoneIds,
              chunkSize,
              VertexAttribIntegerType.Int,
              numBones * sizeof(int),
              new IntPtr(offset * sizeof(int)));
        }

        // Bone weights
        GL.BindBuffer(BufferTarget.ArrayBuffer, this.vboIds_[vboIndex++]);
        GL.BufferData(BufferTarget.ArrayBuffer,
                      new IntPtr(sizeof(float) *
                                 this.boneWeightsData_.Length),
                      this.boneWeightsData_,
                      this.bufferType_);
        for (var offset = 0; offset < numBones; offset += 4) {
          var chunkSize = Math.Min(4, numBones - offset);
          var vertexAttribBoneWeights = vertexAttribIndex++;
          GL.EnableVertexAttribArray(vertexAttribBoneWeights);
          GL.VertexAttribPointer(
              vertexAttribBoneWeights,
              chunkSize,
              VertexAttribPointerType.Float,
              false,
              numBones * sizeof(float),
              offset * sizeof(float));
        }
      }

      // Uv
      if (this.uvData_ != null) {
        for (var i = 0; i < this.uvData_.Length; ++i) {
          var vertexAttribUv = vertexAttribIndex++;
          GL.BindBuffer(BufferTarget.ArrayBuffer, this.vboIds_[vboIndex++]);
          GL.BufferData(BufferTarget.ArrayBuffer,
                        new IntPtr(sizeof(float) * this.uvData_[i].Length),
                        this.uvData_[i],
                        this.bufferType_);
          GL.EnableVertexAttribArray(vertexAttribUv);
          GL.VertexAttribPointer(
              vertexAttribUv,
              UV_SIZE_,
              VertexAttribPointerType.Float,
              false,
              0,
              0);
        }
      }


      // Color
      if (this.colorData_ != null) {
        for (var i = 0; i < this.colorData_.Length; ++i) {
          var vertexAttribColor = vertexAttribIndex++;
          GL.BindBuffer(BufferTarget.ArrayBuffer, this.vboIds_[vboIndex++]);
          GL.BufferData(BufferTarget.ArrayBuffer,
                        new IntPtr(sizeof(float) * this.colorData_[i].Length),
                        this.colorData_[i],
                        this.bufferType_);
          GL.EnableVertexAttribArray(vertexAttribColor);
          GL.VertexAttribPointer(
              vertexAttribColor,
              COLOR_SIZE_,
              VertexAttribPointerType.Float,
              false,
              0,
              0);
        }
      }

      // Make sure the buffers are not changed by outside code
      GlUtil.ResetVao();
      GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
    }
  }
}