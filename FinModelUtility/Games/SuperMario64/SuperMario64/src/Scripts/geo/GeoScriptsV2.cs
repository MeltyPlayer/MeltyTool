using System.Numerics;

using f3dzex2.io;
using f3dzex2.model;

using fin.math.matrix.four;
using fin.model;
using fin.model.impl;
using fin.schema.vector;

using sm64.LevelInfo;
using sm64.memory;
using sm64.scripts;
using sm64.scripts.geo;

namespace sm64.Scripts {
  public sealed class GeoScriptsV2 : IGeoScripts {
    private sealed class PoseTraversalState(
        Sm64IdlePose? idlePose,
        bool buildSkeleton,
        Model3DLods mdlLods) {
      public Sm64IdlePose? IdlePose { get; } = idlePose;
      public bool BuildSkeleton { get; } = buildSkeleton;
      public Model3DLods ModelLods { get; } = mdlLods;
      public int BoneIndex { get; set; }
      public int MaxBoneIndex { get; set; }

      public IBone? CurrentBone { get; set; }
      public IBone? LastBone { get; set; }
      public Matrix4x4 CurrentBoneWorldMatrix { get; set; } = Matrix4x4.Identity;
      public Matrix4x4 LastBoneWorldMatrix { get; set; } = Matrix4x4.Identity;

      public HashSet<(DlModelBuilder lod, uint dlAddress, GeoDrawingLayer layer, Matrix4x4 matrix, bool isBillboard, IBone? bone)>
          AddedDisplayLists { get; } = [];

      public Dictionary<(ModelImpl model, Vector3 pivot, IBone? parentBone), IBoneWeights>
          BillboardBoneWeights { get; } = [];
    }

    private sealed class SwitchFrame(int baseBone) {
      public int BaseBone { get; } = baseBone;
      public int MaxEndBone { get; set; } = baseBone;
      public int Depth { get; set; } = 1;
      public int ChildIndex { get; set; }
      public bool HasStartedChild { get; set; }
    }

    public void parse(
        IReadOnlySm64Memory n64Memory,
        Model3DLods mdlLods,
        ref Level lvl,
        byte seg,
        uint off)
      => this.parse(n64Memory, mdlLods, ref lvl, seg, off, null);

    public void parse(
        IReadOnlySm64Memory n64Memory,
        Model3DLods mdlLods,
        ref Level lvl,
        byte seg,
        uint off,
        Sm64IdlePose? idlePose) {
      var commandList =
          new GeoScriptParser().TryParse(
              n64Memory,
              IoUtils.MergeSegmentedAddress(seg, off),
              n64Memory.AreaId);
      if (commandList == null) {
        return;
      }

      var root = new GeoScriptNode(null, FinMatrix4x4.IDENTITY);
      mdlLods.Node = root;

      var poseState = new PoseTraversalState(
          idlePose,
          mdlLods.BuildSkeletonForAnimatedParts,
          mdlLods) {
          CurrentBone = mdlLods.BuildSkeletonForAnimatedParts
              ? mdlLods.Current2.Model.Skeleton.Root
              : null,
          LastBone = mdlLods.BuildSkeletonForAnimatedParts
              ? mdlLods.Current2.Model.Skeleton.Root
              : null,
      };
      this.Add_(mdlLods, lvl, commandList, root, poseState);
      mdlLods.AnimatedPartCount = poseState.MaxBoneIndex;
    }

    public void Add(
        Model3DLods mdlLods,
        Level lvl,
        IGeoCommandList commandList,
        GeoScriptNode root,
        Sm64IdlePose? idlePose = null) {
      var poseState = new PoseTraversalState(
          idlePose,
          mdlLods.BuildSkeletonForAnimatedParts,
          mdlLods) {
          CurrentBone = mdlLods.BuildSkeletonForAnimatedParts
              ? mdlLods.Current2.Model.Skeleton.Root
              : null,
          LastBone = mdlLods.BuildSkeletonForAnimatedParts
              ? mdlLods.Current2.Model.Skeleton.Root
              : null,
      };
      this.Add_(mdlLods, lvl, commandList, root, poseState);
      mdlLods.AnimatedPartCount = poseState.MaxBoneIndex;
    }

    private void Add_(
        Model3DLods mdlLods,
        Level lvl,
        IGeoCommandList commandList,
        GeoScriptNode root,
        PoseTraversalState poseState,
        bool suppressGeometry = false) {
      var parent = root;
      var lastNode = root;
      var nodeStack = new Stack<GeoScriptNode>();
      var boneStack = new Stack<(IBone? Bone, Matrix4x4 WorldMatrix)>();
      var switchStack = new Stack<SwitchFrame>();
      var pendingSwitch = false;

      var id = 0;

      foreach (var command in commandList.Commands) {
        switch (command) {
          case GeoOpenNodeCommand: {
            if (pendingSwitch) {
              nodeStack.Push(parent);
              boneStack.Push((poseState.CurrentBone, poseState.CurrentBoneWorldMatrix));
              parent = lastNode;
              poseState.CurrentBone = poseState.LastBone;
              poseState.CurrentBoneWorldMatrix = poseState.LastBoneWorldMatrix;
              switchStack.Push(new SwitchFrame(poseState.BoneIndex));
              pendingSwitch = false;
            } else {
              if (switchStack.Count > 0) {
                var top = switchStack.Peek();
                if (top.Depth == 1 && ReferenceEquals(lastNode, parent)) {
                  AdvanceSwitchChild_(top);
                }
                top.Depth++;
              }

              nodeStack.Push(parent);
              boneStack.Push((poseState.CurrentBone, poseState.CurrentBoneWorldMatrix));
              parent = lastNode;
              poseState.CurrentBone = poseState.LastBone;
              poseState.CurrentBoneWorldMatrix = poseState.LastBoneWorldMatrix;
            }
            continue;
          }
          case GeoCloseNodeCommand: {
            pendingSwitch = false;
            if (nodeStack.TryPop(out var poppedParent)) {
              parent = poppedParent;
            }
            if (boneStack.TryPop(out var poppedBone)) {
              poseState.CurrentBone = poppedBone.Bone;
              poseState.CurrentBoneWorldMatrix = poppedBone.WorldMatrix;
            }
            lastNode = parent;
            poseState.LastBone = poseState.CurrentBone;
            poseState.LastBoneWorldMatrix = poseState.CurrentBoneWorldMatrix;
            if (switchStack.Count > 0) {
              var sw = switchStack.Peek();
              sw.Depth--;
              if (sw.Depth == 0) {
                sw.MaxEndBone = Math.Max(sw.MaxEndBone, poseState.BoneIndex);
                poseState.BoneIndex = sw.MaxEndBone;
                switchStack.Pop();

                if (switchStack.Count > 0 && switchStack.Peek().Depth == 1) {
                  var outer = switchStack.Peek();
                  outer.MaxEndBone =
                      Math.Max(outer.MaxEndBone, poseState.BoneIndex);
                  poseState.BoneIndex = outer.BaseBone;
                }
              } else if (sw.Depth == 1) {
                sw.MaxEndBone = Math.Max(sw.MaxEndBone, poseState.BoneIndex);
                poseState.BoneIndex = sw.BaseBone;
              }
            }
            continue;
          }
        }

        pendingSwitch = false;

        if (switchStack.Count > 0 && switchStack.Peek().Depth == 1) {
          AdvanceSwitchChild_(switchStack.Peek());
        }

        var shouldEmitGeometry = !suppressGeometry &&
                                 (mdlLods.IsAreaModel ||
                                  IsInActiveSwitchCase_(switchStack));

        GeoScriptNode current;
        var nextBone = poseState.CurrentBone;
        var nextBoneWorldMatrix = poseState.CurrentBoneWorldMatrix;
        if (command is GeoBillboardCommand geoBillboardCommand) {
          // SM64 geo_process_billboard transforms the translation into parent
          // space and resets the upper 3x3 matrix to scale 1, discarding ancestor
          // scales and rotations while preserving world translation.
          var worldPos = Vector3.Transform(
              new Vector3(geoBillboardCommand.Translation.X,
                          geoBillboardCommand.Translation.Y,
                          geoBillboardCommand.Translation.Z),
              parent.matrix.Impl);
          current = new GeoScriptNode(
              parent,
              FinMatrix4x4Util.FromTranslation(worldPos)) {
              BillboardPivot = worldPos,
          };
        } else {
          IReadOnlyFinMatrix4x4 mulMatrix;
          if (command is GeoAnimatedPartCommand geoAnimatedPartCommand) {
            var boneIdx = poseState.BoneIndex++;
            poseState.MaxBoneIndex =
                Math.Max(poseState.MaxBoneIndex, poseState.BoneIndex);

            var idlePose = poseState.IdlePose;
            if (idlePose != null) {
              var pos = new Vector3(
                  geoAnimatedPartCommand.Translation.X,
                  geoAnimatedPartCommand.Translation.Y,
                  geoAnimatedPartCommand.Translation.Z);
              if (boneIdx == 0) {
                pos += idlePose.RootTranslation;
              }

              var rot = boneIdx < idlePose.BoneRotationsDegrees.Count
                  ? idlePose.BoneRotationsDegrees[boneIdx]
                  : Vector3.Zero;
              mulMatrix = FinMatrix4x4Util
                          .FromTranslation(pos)
                          .MultiplyInPlace(CreateXyzRotationMatrix(rot));
            } else {
              mulMatrix = this.CreateTranslationMatrix_(
                  geoAnimatedPartCommand.Translation);
            }

            if (poseState.BuildSkeleton && poseState.CurrentBone != null) {
              if (!mdlLods.AnimatedBones.TryGetValue(boneIdx, out var partBone)) {
                partBone = poseState.CurrentBone.AddChild(
                    geoAnimatedPartCommand.Translation.X,
                    geoAnimatedPartCommand.Translation.Y,
                    geoAnimatedPartCommand.Translation.Z);
                partBone.Name = $"part_{boneIdx}";
                mdlLods.AnimatedBones[boneIdx] = partBone;
              }
              nextBone = partBone;
              nextBoneWorldMatrix = mulMatrix.Impl * parent.matrix.Impl;
            }
          } else {
            mulMatrix = command switch {
                GeoRotationCommand geoRotationCommand
                    => this.CreateRotationMatrix_(geoRotationCommand.Rotation),
                GeoScaleCommand geoScaleCommand
                    => FinMatrix4x4Util.FromScale(geoScaleCommand.Scale / 65536.0f),
                GeoTranslateAndRotateCommand geoTranslateAndRotateCommand
                    => this.CreateTranslationAndRotationMatrix_(
                        geoTranslateAndRotateCommand.Translation,
                        geoTranslateAndRotateCommand.Rotation),
                GeoTranslationCommand geoTranslationCommand
                    => this.CreateTranslationMatrix_(
                        geoTranslationCommand.Translation),
                _ => FinMatrix4x4.IDENTITY,
            };

            if (poseState.BuildSkeleton && poseState.CurrentBone != null) {
              if (command is GeoScaleCommand scaleCmd) {
                var s = scaleCmd.Scale / 65536.0f;
                var scaleBone = poseState.CurrentBone.AddChild(0, 0, 0);
                scaleBone.Name = $"scale_{id}";
                scaleBone.Transform.LocalScale = new Vector3(s, s, s);
                nextBone = scaleBone;
                nextBoneWorldMatrix = mulMatrix.Impl * parent.matrix.Impl;
              } else if (command is GeoTranslationCommand or GeoRotationCommand or GeoTranslateAndRotateCommand) {
                var rot = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(mulMatrix.Impl));
                var trans = mulMatrix.Impl.Translation;
                var staticBone = poseState.CurrentBone.AddChild(trans.X, trans.Y, trans.Z);
                staticBone.Name = $"node_{id}";
                staticBone.Transform.LocalRotation = rot;
                nextBone = staticBone;
                nextBoneWorldMatrix = mulMatrix.Impl * parent.matrix.Impl;
              }
            }
          }

          // Multiply child transform on the left (mulMatrix * parent.matrix) in row-vector convention
          // without mutating parent.matrix so sibling nodes stay isolated.
          current = new GeoScriptNode(
              parent,
              parent.matrix.Clone().MultiplyInPlace(mulMatrix)) {
              BillboardPivot = parent.BillboardPivot,
          };
        }
        current.ID = id++;
        current.parent = parent;
        lastNode = current;
        poseState.LastBone = nextBone;
        poseState.LastBoneWorldMatrix = nextBoneWorldMatrix;

        mdlLods.Node = current;

        if (command is GeoSwitchCommand) {
          pendingSwitch = true;
        }

        if (command is IGeoCommandWithBranch commandWithBranch) {
          if (commandWithBranch.GeoCommandList != null) {
            this.Add_(mdlLods,
                      lvl,
                      commandWithBranch.GeoCommandList,
                      current,
                      poseState,
                      !shouldEmitGeometry);
          }

          if (!commandWithBranch.StoreReturnAddress) {
            return;
          }
        }

        if (command is GeoSetRenderRangeCommand) {
          mdlLods.AddLod(current);
        }

        if (shouldEmitGeometry &&
            command is IGeoCommandWithDisplayList commandWithDisplayList) {
          AddDisplayList_(
              mdlLods,
              commandWithDisplayList.DisplayListSegmentedAddress,
              commandWithDisplayList.DrawingLayer,
              poseState,
              nextBone);
        }

        if (!pendingSwitch &&
            switchStack.Count > 0 &&
            switchStack.Peek().Depth == 1) {
          var sw = switchStack.Peek();
          sw.MaxEndBone = Math.Max(sw.MaxEndBone, poseState.BoneIndex);
          poseState.BoneIndex = sw.BaseBone;
        }
      }
    }

    internal static IFinMatrix4x4 CreateXyzRotationMatrix(Vector3 degrees)
      => FinMatrix4x4Util
         .FromRotation(new RotationImpl().SetDegrees(0, 0, degrees.Z))
         .MultiplyInPlace(
             FinMatrix4x4Util.FromRotation(
                 new RotationImpl().SetDegrees(0, degrees.Y, 0)))
         .MultiplyInPlace(
             FinMatrix4x4Util.FromRotation(
                 new RotationImpl().SetDegrees(degrees.X, 0, 0)));

    public IFinMatrix4x4 CreateTranslationAndRotationMatrix_(
        Vector3s position,
        Vector3s rotation)
      => this.CreateTranslationMatrix_(position)
             .MultiplyInPlace(this.CreateRotationMatrix_(rotation));

    public IFinMatrix4x4 CreateTranslationMatrix_(Vector3s position)
      => FinMatrix4x4Util.FromTranslation(
          new Vector3(position.X, position.Y, position.Z));

    public IFinMatrix4x4 CreateRotationMatrix_(Vector3s rotation)
      => FinMatrix4x4Util
         .FromRotation(
             new RotationImpl().SetDegrees(0, rotation.Y, 0))
         .MultiplyInPlace(
             FinMatrix4x4Util.FromRotation(
                 new RotationImpl().SetDegrees(rotation.X, 0, 0)))
         .MultiplyInPlace(
             FinMatrix4x4Util.FromRotation(
                 new RotationImpl().SetDegrees(0, 0, rotation.Z)));

    private static void AdvanceSwitchChild_(SwitchFrame frame) {
      if (frame.HasStartedChild) {
        frame.ChildIndex++;
      } else {
        frame.HasStartedChild = true;
      }
    }

    private static bool IsInActiveSwitchCase_(Stack<SwitchFrame> switchStack) {
      foreach (var frame in switchStack) {
        if (frame.ChildIndex > 0) {
          return false;
        }
      }

      return true;
    }

    public void AddDisplayList(
        Model3DLods mdlLods,
        Level lvl,
        uint? displayListAddress,
        GeoDrawingLayer drawingLayer = GeoDrawingLayer.OPAQUE_WITH_AA)
      => AddDisplayList_(mdlLods, displayListAddress, drawingLayer, null, null);

    private static void AddDisplayList_(
        Model3DLods mdlLods,
        uint? displayListAddress,
        GeoDrawingLayer drawingLayer,
        PoseTraversalState? poseState,
        IBone? geometryBone) {
      if ((displayListAddress ?? 0) == 0) {
        return;
      }

      var node = mdlLods.Node;
      var matrix = node?.matrix.Impl ?? Matrix4x4.Identity;
      var isBillboard = node?.BillboardPivot != null;
      if (poseState == null ||
          poseState.AddedDisplayLists.Add(
              (mdlLods.Current2,
               displayListAddress!.Value,
               drawingLayer,
               matrix,
               isBillboard,
               geometryBone))) {
        IBoneWeights? boneWeights = null;
        var vertexMatrix = matrix;
        if (node?.BillboardPivot is { } pivot) {
          boneWeights = GetOrCreateBillboardBoneWeights_(
              mdlLods.Current2.Model,
              pivot,
              poseState);
          vertexMatrix = matrix * Matrix4x4.CreateTranslation(-pivot);
        } else if (poseState?.BuildSkeleton == true &&
                   geometryBone is { } currentBone &&
                   !ReferenceEquals(currentBone,
                                    mdlLods.Current2.Model.Skeleton.Root)) {
          boneWeights = mdlLods.Current2.Model.Skin.GetOrCreateBoneWeights(
              VertexSpace.RELATIVE_TO_BONE,
              currentBone);
          vertexMatrix = Matrix4x4.Identity;
        }

        mdlLods.AddDl(displayListAddress!.Value,
                      drawingLayer,
                      boneWeights,
                      vertexMatrix);
      }
    }

    private static IBoneWeights GetOrCreateBillboardBoneWeights_(
        ModelImpl model,
        Vector3 pivot,
        PoseTraversalState? poseState) {
      var parentBone =
          poseState?.BuildSkeleton == true && poseState.CurrentBone != null
              ? poseState.CurrentBone
              : model.Skeleton.Root;
      if (poseState != null &&
          poseState.BillboardBoneWeights.TryGetValue(
              (model, pivot, parentBone),
              out var existing)) {
        return existing;
      }

      var localPivot = pivot;
      if (poseState?.BuildSkeleton == true &&
          !ReferenceEquals(parentBone, model.Skeleton.Root) &&
          Matrix4x4.Invert(
              poseState.CurrentBoneWorldMatrix.FilterTrs(true, true, false),
              out var invParent)) {
        localPivot = Vector3.Transform(pivot, invParent);
      }

      var billboardBone = parentBone.AddChild(
          localPivot.X,
          localPivot.Y,
          localPivot.Z);
      billboardBone.IgnoreParentScale = true;
      billboardBone.AlwaysFaceTowardsCamera(FaceTowardsCameraType.YAW_AND_PITCH);
      var boneWeights = model.Skin.GetOrCreateBoneWeights(
          VertexSpace.RELATIVE_TO_BONE,
          billboardBone);

      poseState?.BillboardBoneWeights[(model, pivot, parentBone)] = boneWeights;
      return boneWeights;
    }
  }
}