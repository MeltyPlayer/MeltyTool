using System.Numerics;

using f3dzex2.io;

using fin.math.matrix.four;
using fin.model.impl;
using fin.schema.vector;

using sm64.LevelInfo;
using sm64.memory;
using sm64.scripts;
using sm64.scripts.geo;

namespace sm64.Scripts {
  public sealed class GeoScriptsV2 : IGeoScripts {
    private sealed class PoseTraversalState(Sm64IdlePose? idlePose) {
      public Sm64IdlePose? IdlePose { get; } = idlePose;
      public int BoneIndex { get; set; }
      public int MaxBoneIndex { get; set; }
    }

    private sealed class SwitchFrame(int baseBone) {
      public int BaseBone { get; } = baseBone;
      public int MaxEndBone { get; set; } = baseBone;
      public int Depth { get; set; } = 1;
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
          new GeoScriptParser().Parse(IoUtils.MergeSegmentedAddress(seg, off),
                                      n64Memory.AreaId);
      if (commandList == null) {
        return;
      }

      var root = new GeoScriptNode(null, FinMatrix4x4.IDENTITY);
      mdlLods.Node = root;

      var poseState = new PoseTraversalState(idlePose);
      this.Add_(mdlLods, lvl, commandList, root, poseState);
      mdlLods.AnimatedPartCount = poseState.MaxBoneIndex;
    }

    public void Add(
        Model3DLods mdlLods,
        Level lvl,
        IGeoCommandList commandList,
        GeoScriptNode root,
        Sm64IdlePose? idlePose = null) {
      var poseState = new PoseTraversalState(idlePose);
      this.Add_(mdlLods, lvl, commandList, root, poseState);
      mdlLods.AnimatedPartCount = poseState.MaxBoneIndex;
    }

    private void Add_(
        Model3DLods mdlLods,
        Level lvl,
        IGeoCommandList commandList,
        GeoScriptNode root,
        PoseTraversalState poseState) {
      var parent = root;
      var lastNode = root;
      var nodeStack = new Stack<GeoScriptNode>();
      var switchStack = new Stack<SwitchFrame>();
      var pendingSwitch = false;

      var id = 0;

      foreach (var command in commandList.Commands) {
        switch (command) {
          case GeoOpenNodeCommand: {
            nodeStack.Push(parent);
            parent = lastNode;
            if (pendingSwitch) {
              switchStack.Push(new SwitchFrame(poseState.BoneIndex));
              pendingSwitch = false;
            } else if (switchStack.Count > 0) {
              switchStack.Peek().Depth++;
            }
            continue;
          }
          case GeoCloseNodeCommand: {
            pendingSwitch = false;
            if (nodeStack.TryPop(out var poppedParent)) {
              parent = poppedParent;
            }
            lastNode = parent;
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
                        .MultiplyInPlace(CreateXyzRotationMatrix_(rot));
          } else {
            mulMatrix = this.CreateTranslationMatrix_(
                geoAnimatedPartCommand.Translation);
          }
        } else {
          mulMatrix = command switch {
              GeoBillboardCommand geoBillboardCommand
                  => this.CreateTranslationMatrix_(
                      geoBillboardCommand.Translation),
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
        }

        // Multiply child transform on the left (mulMatrix * parent.matrix) in row-vector convention
        // without mutating parent.matrix so sibling nodes stay isolated.
        var current = new GeoScriptNode(
            parent,
            parent.matrix.Clone().MultiplyInPlace(mulMatrix));
        current.ID = id++;
        current.parent = parent;
        lastNode = current;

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
                      poseState);
          }

          if (!commandWithBranch.StoreReturnAddress) {
            return;
          }
        }

        if (command is GeoSetRenderRangeCommand) {
          mdlLods.AddLod(current);
        }

        if (command is IGeoCommandWithDisplayList commandWithDisplayList) {
          this.AddDisplayList(
              mdlLods,
              lvl,
              commandWithDisplayList.DisplayListSegmentedAddress,
              commandWithDisplayList.DrawingLayer);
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

    private static IFinMatrix4x4 CreateXyzRotationMatrix_(Vector3 degrees)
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

    public void AddDisplayList(
        Model3DLods mdlLods,
        Level lvl,
        uint? displayListAddress,
        GeoDrawingLayer drawingLayer = GeoDrawingLayer.OPAQUE_WITH_AA) {
      if ((displayListAddress ?? 0) != 0) {
        mdlLods.AddDl(displayListAddress.Value, drawingLayer);
      }
    }
  }
}