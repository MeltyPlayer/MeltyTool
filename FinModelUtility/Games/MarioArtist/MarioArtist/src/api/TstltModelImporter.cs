using System.Drawing;
using System.Numerics;

using CommunityToolkit.Diagnostics;

using f3dzex2.combiner;
using f3dzex2.displaylist;
using f3dzex2.displaylist.opcodes;
using f3dzex2.displaylist.opcodes.f3dzex2;
using f3dzex2.image;
using f3dzex2.io;
using f3dzex2.model;

using fin.animation.keyframes;
using fin.color;
using fin.data.dictionaries;
using fin.data.queues;
using fin.io;
using fin.math.matrix.four;
using fin.math.rotations;
using fin.model;
using fin.model.io;
using fin.model.io.importers;
using fin.model.util;
using fin.schema.color;
using fin.schema.vector;
using fin.util.linq;
using fin.util.sets;

using marioartist.schema;
using marioartist.schema.talent_studio;
using marioartist.schema.talent_studio.face;

using OneOf;

using schema.binary;
using schema.binary.attributes;


namespace marioartist.api;

using BoneTuple = (IReadOnlyBone bone, Joint joint, int jointIndex);
using ChosenPart0Tuple =
    (SliceSegmentChunk segment, MeshDefinition meshDefinition, SubUnkSection5
    unkSection5,
    ChosenPart0 chosenPart, int unkSection5I, int subUnkSection5I);
using ChosenPart1Tuple
    = (SliceSegmentChunk segment, ChosenPart1 chosenPart, IReadOnlyBone bone,
    bool isHead);

public record TstltModelFileBundle(
    IReadOnlyTreeFile MainFile,
    IReadOnlyTreeDirectory? AnimationsDirectory = null,
    IReadOnlyTreeFile? RomFile = null)
    : IModelFileBundle<TstltModelFileBundle, TstltModelImporter>;

public enum JointIndex {
  // Head bones
  HEAD_ROOT = 0,
  HAIR = 2,
  HAT = 3,
  HELMET = 4,
  NOSE = 5,

  EAR_0 = 6,
  EAR_1 = 7,

  EARRING_0 = 10,
  EARRING_1 = 11,

  // Body bones
  BODY_ROOT = 13,

  // Connects head bones to body
  BODY_HEAD_ADAPTER = 14,

  NECK = 15,

  TORSO = 16,
  HIP = 17,

  UPPER_ARM_0 = 18,
  UPPER_ARM_1 = 19,

  FOREARM_0 = 20,
  FOREARM_1 = 21,

  HAND_0 = 22,
  HAND_1 = 23,

  UPPER_LEG_0 = 24,
  UPPER_LEG_1 = 25,

  LOWER_LEG_0 = 26,
  LOWER_LEG_1 = 27,

  FOOT_0 = 28,
  FOOT_1 = 29,
}

public sealed class TstltModelImporter
    : IModelImporter<TstltModelImporter, TstltModelFileBundle> {
  public const int HARDCODED_MESH_SET_ID = -1;
  public const bool INCLUDE_FACE = true;

  public const bool USE_JANK = true;

  public const bool USE_GRANULAR_MESHES = false;

  public IModel Import(TstltModelFileBundle fileBundle)
    => Import(fileBundle, out _, out _);

  public static IModel Import(TstltModelFileBundle fileBundle,
                              out Gender gender,
                              out Expression[] expressions) {
    using var br = fileBundle.MainFile.OpenReadAsBinary(Endianness.BigEndian);

    var n64Hardware = new N64Hardware<SlicedN64Memory>();
    var rdp = n64Hardware.Rdp = new Rdp {
        Tmem = new NoclipTmem(n64Hardware),
    };
    var rsp = n64Hardware.Rsp = new Rsp {
        GeometryMode = GeometryMode.G_LIGHTING,
    };
    var n64Memory
        = n64Hardware.Memory = new SlicedN64Memory(fileBundle.MainFile);
    n64Memory.SetSegment(0, 0, (uint) br.Length);

    var dlModelBuilder =
        new DlModelBuilder(n64Hardware,
                           fileBundle,
                           fileBundle.MainFile.AsFileSet());

    var model = dlModelBuilder.Model;
    var headSectionOffset = 0x16770;
    br.Position = 0x49C;
    var headSectionLength = br.ReadUInt32();
    var bodySectionOffset = headSectionOffset + headSectionLength;
    var bodySectionLength = br.Length - bodySectionOffset;

    var headSegment = new SliceSegmentChunk {
        OffsetInRom = (uint) headSectionOffset,
        Length = headSectionLength
    };
    var bodySegment = new SliceSegmentChunk {
        OffsetInRom = (uint) bodySectionOffset,
        Length = (uint) bodySectionLength
    };

    br.Position = 0x166ab;
    var selectedGenderIndex = br.ReadByte();
    gender = selectedGenderIndex < 8
        ? (selectedGenderIndex % 2 == 1 ? Gender.GIRL : Gender.BOY)
        : Gender.OTHER;

    br.Position = 0x91bc;
    var skinColor = br.ReadNew<Rgba32>();

    var skinChosenPart = new ChosenPart0();
    skinChosenPart.ChosenColor0.Color = skinColor;

    br.Position = 0x9344;
    expressions = br.ReadNews<Expression>(6);

    br.Position = 0xb840;
    var headChosenPart0s = br.ReadNews<ChosenPart0>(5);
    var headChosenPart0sById = headChosenPart0s.ToDictionary(p => p.Id);
    var headUnkSection5s = br.ReadNews<UnkSection5>(8);

    br.Position = 0xbd08;
    var bodyChosenPart0s = br.ReadNews<ChosenPart0>(8);
    var bodyChosenPart0sById = bodyChosenPart0s.ToDictionary(p => p.Id);
    bodyChosenPart0sById[0] = skinChosenPart;
    var bodyUnkSection5s = br.ReadNews<UnkSection5>(19);

    br.Position = 0xc6c8;
    var headChosenPart1Count = br.ReadInt32();
    var headChosenPart1s = br.ReadNews<ChosenPart1>(headChosenPart1Count);

    br.Position = 0xeb00;
    var bodyChosenPart1Count = br.ReadInt32();
    var bodyChosenPart1s = br.ReadNews<ChosenPart1>(bodyChosenPart1Count);

    br.Position = 0xd530;
    var headMeshDefinitions = br.ReadNews<MeshDefinition>(0x20);

    br.Position = 0xf968;
    var bodyMeshDefinitions = br.ReadNews<MeshDefinition>(0x4C);

    br.Position = 0xa934;
    var joints = br.ReadNews<Joint>(0x1F);
    var originalFlipByJoint = new Dictionary<Joint, Vector3>();

    br.Position = 0xeae0;
    var nosePosition = br.ReadUInt32s(2);
    var noseX = nosePosition[0];
    var noseY = nosePosition[1];
    var faceDlSegmentedAddresses = br.ReadUInt32s(3);

    var permMeshToJoint = Matrix4x4.Identity;
    permMeshToJoint.M11 = 0;
    permMeshToJoint.M12 = 1;
    permMeshToJoint.M13 = 0;
    permMeshToJoint.M21 = 0;
    permMeshToJoint.M22 = 0;
    permMeshToJoint.M23 = 1;
    permMeshToJoint.M31 = 1;
    permMeshToJoint.M32 = 0;
    permMeshToJoint.M33 = 0;
    var permJointToMesh = Matrix4x4.Transpose(permMeshToJoint);

    var neckMatrix = Matrix4x4.Transpose(
        joints[(int) JointIndex.BODY_HEAD_ADAPTER].matrix);
    var headRawInHeadSpaceByJoint = new Dictionary<Joint, Matrix4x4>();
    var headCleanInHeadSpaceByJoint = new Dictionary<Joint, Matrix4x4>();

    foreach (var joint in joints) {
      var matrix = Matrix4x4.Transpose(joint.matrix);

      // Have to do this to flip the scale correctly. Decomposing, replacing
      // the rotation, and then recomposing does not preserve the rotation.
      var scaleX = joint.isFlipped ? -1 : 1;
      originalFlipByJoint[joint] = new Vector3(
          scaleX,
          1,
          1);

      joint.matrix = Matrix4x4.CreateScale(scaleX, 1, 1) * matrix;
    }

    var jointsByParent =
        new BidirectionalDictionary<Joint?, List<(Joint joint, int index)>>();
    for (var i = 0; i < joints.Length; ++i) {
      var joint = joints[i];

      if (i < 13) {
        // Head joints in the file use (+X_side, +Y_up, +Z_fwd), while head
        // display lists use (+X_up, +Y_fwd, +Z_side), and BODY_HEAD_ADAPTER
        // maps (+X_up, +Y_fwd, +Z_side) directly into body world space.
        // Reconstruct raw unflipped transform in head space (joint.matrix
        // above had scaleX applied on row 0 = X_side, which becomes row 2 = Z_side).
        var rawInHeadSpace = permMeshToJoint *
                             (Matrix4x4.CreateScale(originalFlipByJoint[joint]) *
                              joint.matrix) *
                             permJointToMesh;
        var cleanInHeadSpace =
            Matrix4x4.CreateScale(originalFlipByJoint[joint]) * rawInHeadSpace;

        headRawInHeadSpaceByJoint[joint] = rawInHeadSpace;
        headCleanInHeadSpaceByJoint[joint] = cleanInHeadSpace;
        joint.matrix = cleanInHeadSpace * neckMatrix;
      }

      var jointIndex = (JointIndex) i;
      var parentIndex = (int) (jointIndex switch {
          JointIndex.HEAD_ROOT   => JointIndex.BODY_HEAD_ADAPTER,
          < JointIndex.BODY_ROOT => JointIndex.HEAD_ROOT,

          JointIndex.HIP   => JointIndex.BODY_ROOT,
          JointIndex.TORSO => JointIndex.HIP,
          JointIndex.NECK  => JointIndex.TORSO,

          JointIndex.BODY_HEAD_ADAPTER => JointIndex.NECK,

          JointIndex.UPPER_LEG_0 => JointIndex.HIP,
          JointIndex.UPPER_LEG_1 => JointIndex.HIP,

          JointIndex.LOWER_LEG_0 => JointIndex.UPPER_LEG_0,
          JointIndex.LOWER_LEG_1 => JointIndex.UPPER_LEG_1,

          JointIndex.FOOT_0 => JointIndex.LOWER_LEG_0,
          JointIndex.FOOT_1 => JointIndex.LOWER_LEG_1,

          JointIndex.UPPER_ARM_0 => JointIndex.TORSO,
          JointIndex.UPPER_ARM_1 => JointIndex.TORSO,

          JointIndex.FOREARM_0 => JointIndex.UPPER_ARM_0,
          JointIndex.FOREARM_1 => JointIndex.UPPER_ARM_1,

          JointIndex.HAND_0 => JointIndex.FOREARM_0,
          JointIndex.HAND_1 => JointIndex.FOREARM_1,

          _ => (JointIndex) (-1),
      });

      var parentJoint = parentIndex < 0 || parentIndex >= joints.Length
          ? null
          : joints[parentIndex];

      List<(Joint joint, int index)> parentChildren;
      if (jointsByParent.ContainsKey(parentJoint)) {
        parentChildren = jointsByParent[parentJoint];
      } else {
        parentChildren = jointsByParent[parentJoint] =
            [];
      }

      parentChildren.Add((joint, i));
    }

    var finBonesAndJoints = new BoneTuple[joints.Length];
    var originalFlipByBone = new Dictionary<IReadOnlyBone, Vector3>();
    var headCleanInHeadSpaceByBone = new Dictionary<IReadOnlyBone, Matrix4x4>();
    var jointQueue =
        new FinTuple3Queue<(Joint joint, int index), Matrix4x4, IBone>(
            jointsByParent[(Joint?) null]
                .Select(rootJoint => (rootJoint, Matrix4x4.Identity,
                                      model.Skeleton.Root)));
    while (jointQueue.TryDequeue(out var jointAndIndex,
                                 out var parentMatrix,
                                 out var parentFinBone)) {
      var invertedParentMatrix = parentMatrix.AssertInvert();

      var (joint, index) = jointAndIndex;
      var worldMatrix = joint.matrix;
      var localMatrix = worldMatrix * invertedParentMatrix;

      var finBone = parentFinBone.AddChild(localMatrix);
      finBone.Name = $"{(JointIndex) index}: {index}";
      finBonesAndJoints[index] = (finBone, joint, index);

      originalFlipByBone[finBone] = originalFlipByJoint[joint];
      if (headCleanInHeadSpaceByJoint.TryGetValue(joint,
                                                  out var cleanInHeadSpace)) {
        headCleanInHeadSpaceByBone[finBone] = cleanInHeadSpace;
      }

      if (jointsByParent.ContainsKey(joint)) {
        jointQueue.Enqueue(jointsByParent[joint]
                               .Select(childJoint => (
                                           childJoint, worldMatrix,
                                           bone: finBone)));
      }
    }

    MocapAnimationsUtil.TryToAddAnimations(
        model,
        finBonesAndJoints,
        fileBundle.AnimationsDirectory);
    TryToAddAnimations_(model, finBonesAndJoints, fileBundle.RomFile);

    // Adds face
    if (INCLUDE_FACE) {
      var n64ImageReader = new N64ImageParser(n64Hardware);
      var faceTextures
          = br.SubreadAt(
              0x4b0,
              () => Enumerable.Range(0, 3)
                              .Select(i => {
                                var faceImage
                                    = n64ImageReader.Parse(
                                        N64ColorFormat.RGBA,
                                        BitsPerTexel._16BPT,
                                        br.ReadBytes(
                                            2 * 64 * 94),
                                        64,
                                        94);

                                var faceTexture
                                    = model.MaterialManager
                                           .CreateTexture(faceImage);
                                faceTexture.Name = $"face{i}";

                                return faceTexture;
                              })
                              .ToArray());

      TstltExpressionImageGenerator
          .GenerateExpressionTextures(
              model.MaterialManager,
              model.AnimationManager,
              faceTextures[0],
              expressions);

      var faceMeshes = new List<IMesh>();
      if (!USE_GRANULAR_MESHES) {
        faceMeshes.Add(dlModelBuilder.StartNewMesh("face"));
      }

      n64Memory.SetSegment(0xF, headSegment);

      JankTstltUtil.SetCombiner(n64Hardware, true, false);

      var headRootBone = finBonesAndJoints[(int) JointIndex.HEAD_ROOT].Item1;
      var noseBone = finBonesAndJoints[(int) JointIndex.NOSE].Item1;

      rsp.ActiveBoneWeights =
          model.Skin.GetOrCreateBoneWeights(VertexSpace.RELATIVE_TO_BONE,
                                            headRootBone);

      var tmem = rdp.Tmem;
      tmem.HardcodedTexture0 = faceTextures[0];

      for (var i = 0; i < 3; ++i) {
        var offset = (uint) 0x4b0;
        var top = (ushort) (i * 31);
        var bottom = (ushort) (top + 31);

        rdp.Tmem.SetImage(offset,
                          N64ColorFormat.RGBA,
                          BitsPerTexel._16BPT,
                          63,
                          0,
                          top,
                          63,
                          bottom,
                          F3dWrapMode.CLAMP,
                          F3dWrapMode.CLAMP);

        var faceDlSegmentedAddress = faceDlSegmentedAddresses[i];
        if (USE_GRANULAR_MESHES) {
          faceMeshes.Add(dlModelBuilder.StartNewMesh(
                             $"face {i}/3: {faceDlSegmentedAddress.ToHexString()}"));
        }

        dlModelBuilder.AddDl(new DisplayListReader().ReadDisplayList(
                                 n64Hardware.Memory,
                                 new F3dzex2OpcodeParser(),
                                 faceDlSegmentedAddress));
      }

      // Top of head (for bald characters)
      {
        var headDlSegmentedAddresses = br.ReadUInt32s(2);
        rdp.Tmem.SetImageSimple(0x4b0,
                                N64ColorFormat.RGBA,
                                BitsPerTexel._16BPT,
                                64,
                                1,
                                F3dWrapMode.CLAMP,
                                F3dWrapMode.CLAMP);
        for (var i = 1; i >= 0; --i) {
          var headDlSegmentedAddress = headDlSegmentedAddresses[i];
          if (headDlSegmentedAddress == 0) {
            continue;
          }

          if (USE_GRANULAR_MESHES) {
            faceMeshes.Add(dlModelBuilder.StartNewMesh(
                               $"head {i}/2: {headDlSegmentedAddress.ToHexString()}"));
          }

          dlModelBuilder.AddDl(new DisplayListReader().ReadDisplayList(
                                   n64Hardware.Memory,
                                   new F3dzex2OpcodeParser(),
                                   headDlSegmentedAddress));
        }
      }

      var noseDlSegmentedAddress = br.ReadUInt32();
      rsp.ActiveBoneWeights =
          model.Skin.GetOrCreateBoneWeights(VertexSpace.RELATIVE_TO_BONE,
                                            noseBone);

      // These values look super random, but they come from digging into what
      // the game does--it generates a display list like this at runtime.
      var noseUls = (ushort) (noseX - 15);
      var noseUlt = (ushort) (noseY - 22);
      var noseLrs = (ushort) (noseX + 16);
      var noseLrt = (ushort) (noseY + 9);

      rdp.Tmem.SetImage(0x4b0,
                        N64ColorFormat.RGBA,
                        BitsPerTexel._16BPT,
                        63,
                        noseUls,
                        noseUlt,
                        noseLrs,
                        noseLrt,
                        F3dWrapMode.CLAMP,
                        F3dWrapMode.CLAMP);

      if (USE_GRANULAR_MESHES) {
        faceMeshes.Add(dlModelBuilder.StartNewMesh(
                           $"nose: {noseDlSegmentedAddress.ToHexString()}"));
      }

      var noseJoint = joints[(int) JointIndex.NOSE];
      var rawNoseInHead = headRawInHeadSpaceByJoint[noseJoint];
      var cleanNoseInHead = headCleanInHeadSpaceByJoint[noseJoint];
      dlModelBuilder.Matrix =
          Matrix4x4.CreateTranslation(rawNoseInHead.M41, 0, rawNoseInHead.M43) *
          cleanNoseInHead.AssertInvert();

      dlModelBuilder.AddDl(new DisplayListReader().ReadDisplayList(
                               n64Hardware.Memory,
                               new F3dzex2OpcodeParser(),
                               noseDlSegmentedAddress));

      dlModelBuilder.Matrix = Matrix4x4.Identity;

      tmem.HardcodedTexture0 = null;

      foreach (var faceMesh in faceMeshes) {
        foreach (var p in faceMesh.Primitives) {
          p.SetVertexOrder(VertexOrder.COUNTER_CLOCKWISE);
        }
      }
    }

    var headChosenPart0Tuples = headUnkSection5s
        .Select((unkSection5, unkSection5I) => {
          var segment = headSegment;
          return (segment, unkSection5, headMeshDefinitions,
                  headChosenPart0sById, unkSection5I);
        });
    var bodyChosenPart0Tuples = bodyUnkSection5s
        .Select((unkSection5, unkSection5I) => {
          var segment = bodySegment;
          return (segment, unkSection5, bodyMeshDefinitions,
                  bodyChosenPart0sById, unkSection5I);
        });

    var headAndBodyChosenPart0Tuples =
        headChosenPart0Tuples
            .Concat(bodyChosenPart0Tuples)
            .SelectMany(t => {
              var (segment, unkSection5, meshDefinitions, chosenPart0sById,
                  unkSection5I) = t;

              return unkSection5
                     .Subs
                     .Select((subUnkSection5, subUnkSection5I) => {
                       var meshDefinitionI = 4 * unkSection5I + subUnkSection5I;
                       var meshDefinition = meshDefinitions[meshDefinitionI];

                       var chosenPart = chosenPart0sById.GetValueOrDefault(
                           subUnkSection5.ChosenPartId,
                           skinChosenPart);

                       return (segment, meshDefinition, subUnkSection5,
                               chosenPart, unkSection5I, subUnkSection5I);
                     })
                     .Where(t => t.subUnkSection5 is {
                         IsEnabled: true, MeshDefinitionRamAddress: not 0
                     })
                     .Reverse();
            });

    var chosenPart0TuplesByMeshSetId =
        new ListDictionary<uint, ChosenPart0Tuple>();
    foreach (var chosenPart0Tuple in headAndBodyChosenPart0Tuples) {
      chosenPart0TuplesByMeshSetId.Add(
          chosenPart0Tuple.meshDefinition.MeshSetId,
          chosenPart0Tuple);
    }

    var headChosenPart1Tuples = headChosenPart1s.Select(chosenPart => {
      var segment = headSegment;
      return (segment, chosenPart,
              finBonesAndJoints[(uint) JointIndex.BODY_HEAD_ADAPTER].Item1,
              true);
    });
    var bodyChosenPart1Tuples = bodyChosenPart1s.Select(chosenPart => {
      var segment = bodySegment;
      return (segment, chosenPart,
              finBonesAndJoints[(uint) JointIndex.BODY_ROOT].Item1, false);
    });

    var chosenPart1TuplesByMeshSetId =
        new ListDictionary<uint, ChosenPart1Tuple>();
    foreach (var chosenPart1Tuple in headChosenPart1Tuples.Concat(
                 bodyChosenPart1Tuples)) {
      chosenPart1TuplesByMeshSetId.Add(
          chosenPart1Tuple.chosenPart.MeshSetId,
          chosenPart1Tuple);
    }

    // TODO: Add opaque ChosenPart1s here
    AddAllChosenPart0sInPass(
        false,
        model,
        n64Hardware,
        dlModelBuilder,
        finBonesAndJoints,
        skinChosenPart,
        chosenPart0TuplesByMeshSetId,
        originalFlipByBone,
        headCleanInHeadSpaceByBone);
    // TODO: Add transparent ChosenPart1s here
    AddAllChosenPart0sInPass(
        true,
        model,
        n64Hardware,
        dlModelBuilder,
        finBonesAndJoints,
        skinChosenPart,
        chosenPart0TuplesByMeshSetId,
        originalFlipByBone,
        headCleanInHeadSpaceByBone);

    foreach (var (bone, joint, jointIndex) in finBonesAndJoints) {
      var meshSetId = joint.MeshSetId;
      if (chosenPart1TuplesByMeshSetId.TryGetList(
              meshSetId,
              out var chosenPart1Tuples)) {
        foreach (var chosenPart1Tuple in chosenPart1Tuples) {
          if (chosenPart1Tuple.chosenPart.IsLeft != joint.isFlipped) {
            continue;
          }

          var targetBone = chosenPart1Tuple.isHead
              ? bone
              : chosenPart1Tuple.bone;
          Matrix4x4? vertexMatrix =
              headCleanInHeadSpaceByBone.TryGetValue(
                  targetBone,
                  out var cleanInHeadSpace)
                  ? cleanInHeadSpace.AssertInvert()
                  : null;

          TryToAddChosenPart1Tuple_(
              model,
              chosenPart1Tuple,
              n64Hardware,
              dlModelBuilder,
              joint,
              targetBone,
              vertexMatrix,
              skinColor
          );
        }
      }
    }

    foreach (var material in model.MaterialManager.All) {
      if (material is IFixedFunctionMaterial fixedFunctionMaterial) {
        if (fixedFunctionMaterial.TryToGetCompiledDiffuseImage(
                out var compiledDiffuseImage)) {
          // HACK: Generates compiled textures for each material.
          // TODO: Move this upstream so it happens automatically
          var compiledDiffuseTexture
              = model.MaterialManager.CreateTexture(compiledDiffuseImage);
          compiledDiffuseTexture.Name = fixedFunctionMaterial.Name;

          var patternTexture = material.Textures.First();
          compiledDiffuseTexture.WrapModeU = patternTexture.WrapModeU;
          compiledDiffuseTexture.WrapModeV = patternTexture.WrapModeV;

          fixedFunctionMaterial.CompiledTexture = compiledDiffuseTexture;

          // HACK: Fixes transparency
          // TODO: Move this to within F3dzex2 logic
          fixedFunctionMaterial.SetDefaultAlphaCompare();
        }
      }
    }

    return model;
  }

  public static void AddAllChosenPart0sInPass(
      bool isAlphaPass,
      IModel model,
      IN64Hardware<SlicedN64Memory> n64Hardware,
      DlModelBuilder dlModelBuilder,
      BoneTuple[] finBonesAndJoints,
      ChosenPart0 skinChosenPart,
      IReadOnlyListDictionary<uint, ChosenPart0Tuple>
          chosenPart0TuplesByMeshSetId,
      IReadOnlyDictionary<IReadOnlyBone, Vector3> originalFlipByBone,
      IReadOnlyDictionary<IReadOnlyBone, Matrix4x4> headCleanInHeadSpaceByBone) {
    var rdp = n64Hardware.Rdp;

    foreach (var boneTuple in finBonesAndJoints) {
      // TODO: Clears geometry mode
      if (isAlphaPass) {
        rdp.ZCompare = true;
        rdp.ZUpdate = false;
        rdp.ZMode = ZMode.ZMODE_XLU;
        rdp.MultiplyCoverageWithAlpha = false;
        rdp.UseCoverageForAlpha = false;
        rdp.ForceBlending = true;
        rdp.P0 = BlenderPm.G_BL_CLR_IN;
        rdp.A0 = BlenderA.G_BL_0;
        rdp.M0 = BlenderPm.G_BL_CLR_IN;
        rdp.B0 = BlenderB.G_BL_1;
        rdp.P1 = BlenderPm.G_BL_CLR_IN;
        rdp.A1 = BlenderA.G_BL_A_IN;
        rdp.M1 = BlenderPm.G_BL_CLR_MEM;
        rdp.B1 = BlenderB.G_BL_1MA;
      } else {
        rdp.ZCompare = true;
        rdp.ZUpdate = true;
        rdp.ZMode = ZMode.ZMODE_OPA;
        rdp.MultiplyCoverageWithAlpha = false;
        rdp.UseCoverageForAlpha = true;
        rdp.ForceBlending = false;
        rdp.P0 = BlenderPm.G_BL_CLR_IN;
        rdp.A0 = BlenderA.G_BL_0;
        rdp.M0 = BlenderPm.G_BL_CLR_IN;
        rdp.B0 = BlenderB.G_BL_1;
        rdp.P1 = BlenderPm.G_BL_CLR_IN;
        rdp.A1 = BlenderA.G_BL_A_IN;
        rdp.M1 = BlenderPm.G_BL_CLR_MEM;
        rdp.B1 = BlenderB.G_BL_A_MEM;
      }

      FindCorrectJointAndClearStateAndAddChosenPart0Meshes(
          isAlphaPass,
          model,
          n64Hardware,
          dlModelBuilder,
          boneTuple,
          skinChosenPart,
          chosenPart0TuplesByMeshSetId,
          originalFlipByBone,
          headCleanInHeadSpaceByBone);
    }
  }

  public static void FindCorrectJointAndClearStateAndAddChosenPart0Meshes(
      bool isAlphaPass,
      IModel model,
      IN64Hardware<SlicedN64Memory> n64Hardware,
      DlModelBuilder dlModelBuilder,
      BoneTuple boneTuple,
      ChosenPart0 skinChosenPart,
      IReadOnlyListDictionary<uint, ChosenPart0Tuple>
          chosenPart0TuplesByMeshSetId,
      IReadOnlyDictionary<IReadOnlyBone, Vector3> originalFlipByBone,
      IReadOnlyDictionary<IReadOnlyBone, Matrix4x4> headCleanInHeadSpaceByBone) {
    var (_, joint, jointIndex) = boneTuple;

    var meshSetId = joint.MeshSetId;
    if (chosenPart0TuplesByMeshSetId.TryGetList(
            meshSetId,
            out var chosenPart0Tuples)) {
      // TODO: This only sometimes works
      var chosenPart0TuplesInOrder =
          jointIndex is not (int) JointIndex.TORSO
              ? chosenPart0Tuples.AsEnumerable()
              : chosenPart0Tuples.Reverse();

      var firstChosenPart0Tuple = chosenPart0TuplesInOrder.First();
      foreach (var chosenPart0Tuple in chosenPart0TuplesInOrder) {
        var isFirst = chosenPart0Tuple.unkSection5I ==
                      firstChosenPart0Tuple.unkSection5I;

        AddChosenPart0MeshesForJoint(
            isAlphaPass,
            model,
            n64Hardware,
            dlModelBuilder,
            chosenPart0Tuple,
            boneTuple,
            isFirst,
            skinChosenPart,
            originalFlipByBone,
            headCleanInHeadSpaceByBone);
      }
    }
  }

  public static void AddChosenPart0MeshesForJoint(
      bool isAlphaPass,
      IModel model,
      IN64Hardware<SlicedN64Memory> n64Hardware,
      DlModelBuilder dlModelBuilder,
      ChosenPart0Tuple chosenPart0Tuple,
      BoneTuple boneTuple,
      bool useParentBone,
      ChosenPart0 skinChosenPart,
      IReadOnlyDictionary<IReadOnlyBone, Vector3> originalFlipByBone,
      IReadOnlyDictionary<IReadOnlyBone, Matrix4x4> headCleanInHeadSpaceByBone) {
    // Loosely based on logic from decomp at 0x803186d8

    var (segment, meshDefinition, unkSection5, chosenPart0, unkSection5I,
        subUnkSection5I) = chosenPart0Tuple;

    if (HARDCODED_MESH_SET_ID != -1 &&
        meshDefinition.MeshSetId != HARDCODED_MESH_SET_ID) {
      return;
    }

    // HACK: Not really sure how this works in-game, but this is necessary to
    // fix hair.
    n64Hardware.Memory.SetSegment(0xF, segment);
    if (meshDefinition.MeshSegmentedAddresses.TryGetFirst(
            i => i != 0,
            out var firstMeshSegmentedAddress) &&
        n64Hardware.Memory
                   .TryToOpenPossibilitiesAtSegmentedAddress(
                       firstMeshSegmentedAddress,
                       out var possibilities) &&
        possibilities.TryGetFirst(out var sbr)) {
      var relativeMeshBaseOffset = sbr.Position;
      var absoluteMeshOffset = segment.OffsetInRom + relativeMeshBaseOffset;

      sbr.Position = relativeMeshBaseOffset + 4 * 3;
      var vertexSectionSize = sbr.ReadUInt32();

      sbr.Position = relativeMeshBaseOffset + 4 * 8;
      var relativeVertexSectionOffset = sbr.ReadUInt32();
      var absoluteVertexSectionOffset
          = absoluteMeshOffset + relativeVertexSectionOffset;

      n64Hardware.Memory.SetSegment(0xE,
                                    (uint) absoluteVertexSectionOffset,
                                    vertexSectionSize);
    }

    // From decomp, at 0x80116b6c
    var rsp = n64Hardware.Rsp;
    rsp.PrimColor = Color.FromArgb(0xd2, 0xff, 0xff, 0xff);
    rsp.PrimLodFraction = 1f * 0x7f / 0x100;

    int[] patternIndices;
    if (isAlphaPass) {
      patternIndices = [0xa, 0xb, 0xc];
    } else {
      patternIndices = [0x0, 0x1, 0x3, 0x4, 0x5, 0x2, 0x6, 0x7, 0x8, 0x9];
    }

    foreach (var patternIndex in patternIndices) {
      var primitiveDlSegmentedAddress
          = meshDefinition.PrimitiveDisplayListSegmentedAddresses[patternIndex];
      var vertexDlSegmentedAddress
          = meshDefinition.VertexDisplayListSegmentedAddresses[patternIndex];

      if (primitiveDlSegmentedAddress == 0) {
        continue;
      }

      // TODO: Does an extra loop internally, why??
      {
        // TODO: Does some kind of check for these to make sure it doesn't
        // add redundant DLs. Are these needed??

        ChosenPart0Util.SetUpOtherModeLAndCombiner(
            n64Hardware,
            patternIndex,
            0);

        ChosenPart0Util.SetUp(n64Hardware, chosenPart0, patternIndex);
        if (chosenPart0.Id == 0) {
          ChosenPart0Util.SetUpInvertedEnvironmentColorOrSomethingElse(
              n64Hardware,
              skinChosenPart.ChosenColor0);
        }

        // TODO: Does actually set culling here internally, but we should use accurate logic
        if (USE_JANK) {
          n64Hardware.Rsp.CullingMode
              = JankTstltUtil.GetCullingModeForChosenPartId(chosenPart0.Id);
        }

        var (childBone, joint, jointIndex) = boneTuple;
        var parentBone = childBone.Parent!;

        var isHeadPart = headCleanInHeadSpaceByBone.TryGetValue(
            childBone,
            out var cleanChildInHead);
        var primitiveDlVertexMatrix = isHeadPart
            ? cleanChildInHead.AssertInvert()
            : Matrix4x4.CreateScale(originalFlipByBone[childBone]);
        var primitiveDlBoneWeights = model.Skin.GetOrCreateBoneWeights(
            VertexSpace.RELATIVE_TO_BONE,
            childBone);

        // HACK: What a fucking nightmare. Why does being first impact this????
        Matrix4x4 vertexMatrix;
        IBoneWeights vertexDlBoneWeights;
        if (!useParentBone) {
          vertexMatrix = primitiveDlVertexMatrix;
          vertexDlBoneWeights = primitiveDlBoneWeights;
        } else if (isHeadPart) {
          vertexMatrix = headCleanInHeadSpaceByBone.TryGetValue(
                             parentBone,
                             out var cleanParentInHead)
              ? cleanParentInHead.AssertInvert()
              : Matrix4x4.Identity;
          vertexDlBoneWeights = model.Skin.GetOrCreateBoneWeights(
              VertexSpace.RELATIVE_TO_BONE,
              parentBone);
        } else if (!joint.isFlipped ||
                   jointIndex is not ((int) JointIndex.UPPER_ARM_1
                                      or (int) JointIndex.UPPER_LEG_1)) {
          vertexMatrix
              = Matrix4x4.CreateScale(originalFlipByBone[parentBone]);
          vertexDlBoneWeights = model.Skin.GetOrCreateBoneWeights(
              VertexSpace.RELATIVE_TO_BONE,
              parentBone);
        } else {
          // HACK: Flips shoulder/hip across the axis.
          vertexMatrix = Matrix4x4.CreateScale(1, -1, 1);
          vertexDlBoneWeights = model.Skin.GetOrCreateBoneWeights(
              VertexSpace.RELATIVE_TO_BONE,
              parentBone);
        }

        (uint, Matrix4x4?, IBoneWeights)[] displayLists
            = vertexDlSegmentedAddress == 0
                ? [
                    (primitiveDlSegmentedAddress,
                     primitiveDlVertexMatrix,
                     primitiveDlBoneWeights)
                ]
                : [
                    (vertexDlSegmentedAddress,
                     vertexMatrix,
                     vertexDlBoneWeights),
                    (primitiveDlSegmentedAddress,
                     primitiveDlVertexMatrix,
                     primitiveDlBoneWeights)
                ];

        var mesh = TstltUtil.AddDisplayLists(
            model,
            segment,
            n64Hardware,
            dlModelBuilder,
            $"joint({(JointIndex) jointIndex}): chosenPart0(id: {chosenPart0.Id}, meshSetId: {meshDefinition.MeshSetId}, unkSection5: {unkSection5I}, subUnkSection5: {subUnkSection5I}, patternIndex: {patternIndex})",
            joint.isFlipped,
            displayLists);

        dlModelBuilder.TransparentCutoff = .5f;
      }
    }
  }

  private static void TryToAddChosenPart1Tuple_(
      IModel model,
      ChosenPart1Tuple chosenPart1Tuple,
      N64Hardware<SlicedN64Memory> n64Hardware,
      DlModelBuilder dlModelBuilder,
      Joint joint,
      IReadOnlyBone bone,
      Matrix4x4? vertexMatrix,
      Rgba32 skinColor) {
    var (segment, chosenPart1, _, isHead) = chosenPart1Tuple;

    if (HARDCODED_MESH_SET_ID != -1 &&
        chosenPart1.MeshSetId != HARDCODED_MESH_SET_ID) {
      return;
    }

    n64Hardware.Memory.SetSegment(0xF, segment);

    // TODO: Is this correct??
    var dlIndex = 3;
    var dlCount = 2;

    JankTstltUtil.ResetRspAndRdp(n64Hardware);

    n64Hardware.Rsp.CullingMode
        = JankTstltUtil.GetCullingModeForMeshSetId(joint.MeshSetId);

    switch (isHead, chosenPart1Tuple.chosenPart.MeshSetId) {
      // Ear
      case (true, 6): {
        // HACK: Hardcodes ear color to skin color.
        JankTstltUtil.SetCombiner(
            n64Hardware,
            true,
            false,
            OneOf<uint, Color>.FromT1(skinColor.ToSystemColor()));
        n64Hardware.Rsp.EnvironmentColor = Color.FromArgb(
            0xFF,
            (byte) (0xFF - skinColor.Rb),
            (byte) (0xFF - skinColor.Gb),
            (byte) (0xFF - skinColor.Bb));
        n64Hardware.Rsp.PrimColor = Color.FromArgb(0xD2, 0, 0, 0);
        break;
      }
      // Beard
      case (true, 7): {
        // HACK: Hardcodes pattern 7.
        JankTstltUtil.SetCombiner(
            n64Hardware,
            true,
            false,
            OneOf<uint, Color>.FromT0(0x0F003800));
        break;
      }
      // Glasses
      case (true, 8): {
        // HACK: Hardcodes cycle count to 2.
        n64Hardware.Rdp.CycleType = CycleType.TWO_CYCLE;
        break;
      }
    }

    var boneWeights
        = model.Skin.GetOrCreateBoneWeights(VertexSpace.RELATIVE_TO_BONE, bone);
    TstltUtil.AddDisplayLists(
        model,
        segment,
        n64Hardware,
        dlModelBuilder,
        $"chosenPart1({chosenPart1.MeshSetId})",
        joint.isFlipped,
        chosenPart1.DisplayListSegmentedAddresses
                   .Skip(dlIndex)
                   .Take(dlCount)
                   .Where(dlSegmentedAddress => dlSegmentedAddress != 0)
                   .Select(dlSegmentedAddress
                               => (dlSegmentedAddress, vertexMatrix,
                                   boneWeights)));

    JankTstltUtil.ResetRspAndRdp(n64Hardware);

    dlModelBuilder.TransparentCutoff = .5f;
  }

  private static void TryToAddAnimations_(
      IModel finModel,
      BoneTuple[] finBonesAndJoints,
      IReadOnlyTreeFile? romFile) {
    if (romFile == null) {
      return;
    }

    using var br = romFile.OpenReadAsBinary(Endianness.BigEndian);
    br.Position = 0x1DEAC4;

    var finAnimationManager = finModel.AnimationManager;

    const uint SEGMENT_4_OFFSET = 0x1C0CD0;

    // Matches the game's 15-slot humanoid table at 0x80197114.
    JointIndex[] slotJointIndices = [
        JointIndex.BODY_HEAD_ADAPTER,
        JointIndex.TORSO,
        JointIndex.HIP,
        JointIndex.UPPER_ARM_0,
        JointIndex.FOREARM_0,
        JointIndex.HAND_0,
        JointIndex.UPPER_LEG_0,
        JointIndex.LOWER_LEG_0,
        JointIndex.FOOT_0,
        JointIndex.UPPER_ARM_1,
        JointIndex.FOREARM_1,
        JointIndex.HAND_1,
        JointIndex.UPPER_LEG_1,
        JointIndex.LOWER_LEG_1,
        JointIndex.FOOT_1,
    ];
    int[] slotRemap = [1, 0, 3, 4, 5, 9, 10, 11, 6, 7, 8, 12, 13, 14, 2];

    var bones = new IReadOnlyBone[15];
    var isFlipped = new bool[15];
    for (var s = 0; s < 15; ++s) {
      var (bone, joint, _) = finBonesAndJoints[(int) slotJointIndices[s]];
      bones[s] = bone;
      isFlipped[s] = joint.isFlipped;
    }

    var hipRestY = bones[2].Transform.WorldMatrix.Translation.Y;
    var hipScale = hipRestY / 400f;

    for (var i = 0; i < 96; ++i) {
      var keyframeCount = br.ReadUInt16();
      var frameCount = br.ReadUInt16();

      var segmentedAddress0 = br.ReadUInt32();
      var segmentedAddress1 = br.ReadUInt32();
      var segmentedAddress2 = br.ReadUInt32();
      var segmentedAddress3 = br.ReadUInt32();

      if (keyframeCount == 0 || frameCount == 0) {
        continue;
      }

      var finAnimation = finAnimationManager.AddAnimation();
      finAnimation.Name = $"pose_{i}";
      finAnimation.FrameCount = frameCount;
      finAnimation.FrameRate = 30;

      var boneTracks = Array.ConvertAll(
          bones,
          b => finAnimation.GetOrCreateBoneTracks(b));
      var hipTranslations = boneTracks[2].UseCombinedTranslationKeyframes();
      var rotationTracks = Array.ConvertAll(
          boneTracks,
          bt => bt.UseCombinedQuaternionKeyframes());

      IoUtils.SplitSegmentedAddress(segmentedAddress0, out _, out var offset0);
      IoUtils.SplitSegmentedAddress(segmentedAddress1, out _, out var offset1);
      IoUtils.SplitSegmentedAddress(segmentedAddress2, out _, out var offset2);
      IoUtils.SplitSegmentedAddress(segmentedAddress3, out _, out var offset3);

      var keyframeTimes = br.SubreadAt(SEGMENT_4_OFFSET + offset0,
                                       () => br.ReadUInt16s(keyframeCount));

      var p1Keyframes = br.SubreadAt(SEGMENT_4_OFFSET + offset1, () => {
        var arr = new float[keyframeCount][];
        for (var k = 0; k < keyframeCount; ++k) {
          var kf = new float[11];
          for (var c = 0; c < 11; ++c) {
            kf[c] = br.ReadInt16() * 0.1f;
          }
          arr[k] = kf;
        }
        return arr;
      });

      var p2Keyframes = br.SubreadAt(SEGMENT_4_OFFSET + offset2, () => {
        var arr = new Vector3[keyframeCount][];
        for (var k = 0; k < keyframeCount; ++k) {
          var kf = new Vector3[8];
          for (var c = 0; c < 8; ++c) {
            kf[c] = new Vector3(br.ReadInt16(), br.ReadInt16(), br.ReadInt16());
          }
          arr[k] = kf;
        }
        return arr;
      });

      var p3Keyframes = br.SubreadAt(SEGMENT_4_OFFSET + offset3, () => {
        var arr = new Vector3[keyframeCount][];
        for (var k = 0; k < keyframeCount; ++k) {
          var kf = new Vector3[6];
          for (var c = 0; c < 6; ++c) {
            kf[c] = new Vector3(br.ReadInt16(), br.ReadInt16(), br.ReadInt16());
          }
          arr[k] = kf;
        }
        return arr;
      });

      var p1 = new float[11];
      var p2 = new Vector3[14];
      var partMatrices = new Matrix4x4[15];
      var poseSlots = new Matrix4x4[15];
      var globalMatrixByBone = new Dictionary<IReadOnlyBone, Matrix4x4>();

      Matrix4x4 GetAnimatedWorldMatrix(IReadOnlyBone? bone) {
        if (bone == null) {
          return Matrix4x4.Identity;
        }
        if (globalMatrixByBone.TryGetValue(bone, out var animated)) {
          return animated;
        }
        return bone.Transform.LocalMatrix * GetAnimatedWorldMatrix(bone.Parent);
      }

      for (var f = 0; f < frameCount; ++f) {
        InterpolatePoseFrame_(
            f,
            frameCount,
            keyframeTimes,
            p1Keyframes,
            p2Keyframes,
            p3Keyframes,
            p1,
            p2);

        SolvePoseFrameMatrices_(p1, p2, partMatrices);

        for (var p = 0; p < 15; ++p) {
          var m = partMatrices[p];
          if (p == 0) {
            m = TranslateRow0_(RotZ_(m, 90f), -134f);
          } else if (p == 1) {
            m = RotX_(RotZ_(RotY_(m, p1[0]), 90f), 90f);
          } else if (p == 14) {
            m = TranslateRow0_(RotZ_(m, -90f), -34f);
          } else if (p == 4 || p == 7) {
            m = RotX_(RotZ_(m, -90f), 180f);
          } else if (p == 10 || p == 13) {
            m = RotY_(RotZ_(m, 180f), -90f);
          } else {
            m = RotX_(RotZ_(m, -90f), -90f);
          }

          poseSlots[slotRemap[p]] = m;
        }

        globalMatrixByBone.Clear();
        for (var s = 0; s < 15; ++s) {
          var m = poseSlots[s];
          if (isFlipped[s]) {
            m = Matrix4x4.CreateScale(-1, 1, -1) * m;
          }
          globalMatrixByBone[bones[s]] = m;
        }

        for (var s = 0; s < 15; ++s) {
          var bone = bones[s];
          var matrix = globalMatrixByBone[bone];
          if (bone.Parent != null) {
            matrix *= GetAnimatedWorldMatrix(bone.Parent).AssertInvert();
          }

          matrix.AssertDecompose(out var translation, out var rotation, out _);

          if (s == 2) {
            hipTranslations.SetKeyframe(f, translation * hipScale);
          }
          rotationTracks[s].SetKeyframe(f, rotation);
        }
      }
    }
  }

  private static void InterpolatePoseFrame_(
      int f,
      int frameCount,
      ushort[] keyframeTimes,
      float[][] p1Keyframes,
      Vector3[][] p2Keyframes,
      Vector3[][] p3Keyframes,
      float[] p1Out,
      Vector3[] p2Out) {
    var kc = keyframeTimes.Length;
    if (kc == 1) {
      Array.Copy(p1Keyframes[0], p1Out, 11);
      Array.Copy(p2Keyframes[0], 0, p2Out, 0, 8);
      Array.Copy(p3Keyframes[0], 0, p2Out, 8, 6);
      return;
    }

    var curr = kc - 1;
    var next = 0;
    var duration = keyframeTimes[0] + frameCount - keyframeTimes[curr];
    var delta = f < keyframeTimes[0]
        ? f + frameCount - keyframeTimes[curr]
        : f - keyframeTimes[curr];

    for (var k = 0; k < kc - 1; ++k) {
      if (f >= keyframeTimes[k] && f < keyframeTimes[k + 1]) {
        curr = k;
        next = k + 1;
        delta = f - keyframeTimes[k];
        duration = keyframeTimes[k + 1] - keyframeTimes[k];
        break;
      }
    }

    var u = duration <= 0 ? 0f : Math.Clamp((float) delta / duration, 0f, 1f);
    var halfAngle = u * MathF.PI * 0.5f;
    var w1 = 0.5f * (1f - MathF.Cos(u * MathF.PI));
    var d80 = Math.Max(1f, MathF.Truncate(duration * 0.8f + 0.5f));
    var w2 = u <= 0.8f
        ? 0.5f * (1f - MathF.Cos(Math.Clamp(delta / d80, 0f, 1f) * MathF.PI))
        : 1f;
    var sinHalf = MathF.Sin(halfAngle);
    var oneMinusCosHalf = 1f - MathF.Cos(halfAngle);
    var w3 = 0.4f * oneMinusCosHalf + 0.6f * sinHalf;
    var w4 = 0.7f * oneMinusCosHalf + 0.3f * sinHalf;
    var w5 = sinHalf;
    var w6Next = oneMinusCosHalf;

    var p1Curr = p1Keyframes[curr];
    var p1Next = p1Keyframes[next];
    for (var c = 0; c < 11; ++c) {
      var w = (c == 0 || c == 9 || c == 10) ? w1 : u;
      p1Out[c] = p1Curr[c] + (p1Next[c] - p1Curr[c]) * w;
    }

    var p2Curr = p2Keyframes[curr];
    var p2Next = p2Keyframes[next];
    var p3Curr = p3Keyframes[curr];
    var p3Next = p3Keyframes[next];

    var stepMode = 0;
    if (p2Curr[6].Y < 50f &&
        p2Curr[7].Y < 50f &&
        (p2Next[6].Y >= 50f || p2Next[7].Y >= 50f)) {
      stepMode = 1;
    } else if (p2Curr[6].Y >= 50f &&
               p2Curr[7].Y >= 50f &&
               (p2Next[6].Y < 50f || p2Next[7].Y < 50f)) {
      stepMode = 2;
    }

    for (var v = 0; v < 8; ++v) {
      var a = p2Curr[v];
      var b = p2Next[v];
      if (v == 6 || v == 7) {
        var dx = b.X - a.X;
        var dz = b.Z - a.Z;
        var w = dx * dx + dz * dz >= 900f ? w2 : w1;
        p2Out[v] = Vector3.Lerp(a, b, w);
      } else if (v == 4 || v == 5) {
        p2Out[v] = new Vector3(
            a.X + (b.X - a.X) * u,
            a.Y + (b.Y - a.Y) * w1,
            a.Z + (b.Z - a.Z) * u);
      } else if (v == 0 || v == 3) {
        var wy = stepMode == 1 ? w5 : stepMode == 2 ? w6Next : w4;
        p2Out[v] = new Vector3(
            a.X + (b.X - a.X) * w4,
            a.Y + (b.Y - a.Y) * wy,
            a.Z + (b.Z - a.Z) * w4);
      } else if (v == 2) {
        var wy = stepMode == 1 ? w5 : stepMode == 2 ? w6Next : w3;
        p2Out[v] = new Vector3(
            a.X + (b.X - a.X) * w3,
            a.Y + (b.Y - a.Y) * wy,
            a.Z + (b.Z - a.Z) * w3);
      } else {
        p2Out[v] = Vector3.Lerp(a, b, u);
      }
    }

    for (var v = 0; v < 6; ++v) {
      var w = (v == 4 || v == 5) ? w1 : u;
      p2Out[8 + v] = Vector3.Lerp(p3Curr[v], p3Next[v], w);
    }
  }

  private static void SolvePoseFrameMatrices_(
      float[] p1,
      Vector3[] p2,
      Matrix4x4[] partMatrices) {
    var headRoll = p1[0];
    var faTwist0 = p1[1];
    var handRot0 = p1[2];
    var faTwist1 = p1[3];
    var handRot1 = p1[4];
    var armSwivel0 = p1[5];
    var armSwivel1 = p1[6];
    var legSwivel0 = p1[7];
    var legSwivel1 = p1[8];
    var torsoTwist = p1[9];
    var hipTwist = p1[10];

    var (torsoSin, torsoCos) = MathF.SinCos(torsoTwist * FinTrig.DEG_2_RAD);
    var (hipSin, hipCos) = MathF.SinCos(hipTwist * FinTrig.DEG_2_RAD);

    var legPole0 = ComputePole_(
        p2[0] - p2[3],
        new Vector3(hipCos, 0, hipSin),
        p2[3],
        p2[3] - p2[6],
        p2[6],
        legSwivel0,
        isArm: false);
    var legPole1 = ComputePole_(
        p2[0] - p2[3],
        new Vector3(hipCos, 0, hipSin),
        p2[3],
        p2[3] - p2[7],
        p2[7],
        legSwivel1,
        isArm: false);

    var armPole0 = ComputePole_(
        p2[2] - p2[3],
        new Vector3(torsoCos, 0, torsoSin),
        p2[2],
        p2[4] - p2[2],
        p2[4],
        armSwivel0,
        isArm: true);
    var armPole1 = ComputePole_(
        p2[2] - p2[3],
        new Vector3(torsoCos, 0, torsoSin),
        p2[2],
        p2[5] - p2[2],
        p2[5],
        armSwivel1,
        isArm: true);

    p2[8] = SolveTwoBoneIk_(p2[2], p2[4], armPole0, isLeg: false);
    p2[9] = SolveTwoBoneIk_(p2[2], p2[5], armPole1, isLeg: false);
    p2[10] = SolveTwoBoneIk_(p2[3], p2[6], legPole0, isLeg: true);
    p2[11] = SolveTwoBoneIk_(p2[3], p2[7], legPole1, isLeg: true);

    var negTorsoRow1 = Vector3.Zero;
    var shoulderBase = Vector3.Zero;

    void BuildPartMatrix(int partIndex) {
      var m = Matrix4x4.Identity;
      if (partIndex == 8 || partIndex == 11) {
        var kneeIdx = partIndex == 8 ? 10 : 11;
        var footIdx = partIndex == 8 ? 6 : 7;
        var row1 = SafeNormalize_(p2[3] - p2[kneeIdx]);
        var d2 = MathF.Max(0.001f, (p2[3] - p2[footIdx]).LengthSquared());
        var mid = p2[3] + (p2[footIdx] - p2[3]) * ((10560f + d2) / (2f * d2));
        var row2 = SafeNormalize_(-(mid - p2[kneeIdx]));
        var row0 = SafeNormalize_(Vector3.Cross(row1, row2));
        row2 = SafeNormalize_(Vector3.Cross(row0, row1));
        m = FromBasis_(row0, row1, row2, p2[kneeIdx]);
      } else if (partIndex == 2 || partIndex == 5) {
        var elbowIdx = partIndex == 2 ? 8 : 9;
        var handIdx = partIndex == 2 ? 4 : 5;
        var row1 = SafeNormalize_(p2[2] - p2[elbowIdx]);
        var d2 = MathF.Max(0.001f, (p2[2] - p2[handIdx]).LengthSquared());
        var mid = p2[2] + (p2[handIdx] - p2[2]) * ((1776f + d2) / (2f * d2));
        var row2 = SafeNormalize_(mid - p2[elbowIdx]);
        var row0 = SafeNormalize_(Vector3.Cross(row1, row2));
        row2 = SafeNormalize_(Vector3.Cross(row0, row1));
        m = FromBasis_(row0, row1, row2, p2[elbowIdx]);
      } else if (partIndex == 0) {
        var row1 = SafeNormalize_(p2[2] - p2[3]);
        var row2 = SafeNormalize_(Vector3.Cross(Vector3.UnitX, row1));
        var row0 = SafeNormalize_(Vector3.Cross(row1, row2));
        var mm = RotY_(FromBasis_(row0, row1, row2, Vector3.Zero),
                       hipTwist - torsoTwist);
        var mmRow1 = GetRow_(mm, 1);
        row0 = SafeNormalize_(Vector3.Cross(mmRow1, GetRow_(mm, 2)));
        row2 = SafeNormalize_(Vector3.Cross(row0, mmRow1));
        m = FromBasis_(row0, mmRow1, row2, p2[2]);
      } else if (partIndex == 1) {
        var row1 = SafeNormalize_(p2[1] - p2[2]);
        var row2 = SafeNormalize_(Vector3.Cross(negTorsoRow1, row1));
        var row0 = SafeNormalize_(Vector3.Cross(row1, row2));
        row2 = SafeNormalize_(Vector3.Cross(row0, row1));
        m = FromBasis_(row0, row1, row2, p2[2]);
      } else if (partIndex == 14) {
        var row2 = new Vector3(-hipSin, 0, hipCos);
        var row1 = SafeNormalize_(p2[0] - p2[3]);
        var row0 = SafeNormalize_(Vector3.Cross(row1, row2));
        row2 = SafeNormalize_(Vector3.Cross(row0, row1));
        m = FromBasis_(row0, row1, row2, p2[3]);
      } else if (partIndex == 9 || partIndex == 12) {
        var thighIdx = partIndex == 9 ? 8 : 11;
        var footIdx = partIndex == 9 ? 6 : 7;
        var kneeIdx = partIndex == 9 ? 10 : 11;
        m = TranslateRow1_(NormBasis_(partMatrices[thighIdx]), -190.47f);
        var vToFoot = p2[footIdx] - p2[kneeIdx];
        var a22 = (p2[3] - p2[kneeIdx]).LengthSquared();
        var b22 = vToFoot.LengthSquared();
        var d22 = (p2[3] - p2[footIdx]).LengthSquared();
        var ang = AcosDeg_((d22 - a22 - b22) /
                           (-2f * MathF.Sqrt(a22) * MathF.Sqrt(b22)));
        if (ang > 0f) {
          ang -= 180f;
        }
        m = RotX_(m, -ang);
      } else if (partIndex == 10 || partIndex == 13) {
        var shinIdx = partIndex == 10 ? 9 : 12;
        var footIdx = partIndex == 10 ? 6 : 7;
        m = TranslateRow1_(NormBasis_(partMatrices[shinIdx]), -162.897f);
        m = LevelFootMatrix_(m, p2[footIdx].Y);
      } else if (partIndex == 3 || partIndex == 6) {
        var armIdx = partIndex == 3 ? 2 : 5;
        var elbowIdx = partIndex == 3 ? 8 : 9;
        var handIdx = partIndex == 3 ? 4 : 5;
        var faTwist = partIndex == 3 ? faTwist0 : faTwist1;
        m = TranslateRow1_(NormBasis_(partMatrices[armIdx]), -115f);
        var vToHand = p2[handIdx] - p2[elbowIdx];
        var a22 = (p2[2] - p2[elbowIdx]).LengthSquared();
        var b22 = vToHand.LengthSquared();
        var d22 = (p2[2] - p2[handIdx]).LengthSquared();
        var ang = AcosDeg_((d22 - a22 - b22) /
                           (-2f * MathF.Sqrt(a22) * MathF.Sqrt(b22)));
        if (ang > 0f) {
          ang -= 180f;
        }
        m = RotY_(RotX_(m, ang), faTwist * 0.3f);
      } else if (partIndex == 4 || partIndex == 7) {
        var faIdx = partIndex == 4 ? 3 : 6;
        var faTwist = partIndex == 4 ? faTwist0 : faTwist1;
        var handRot = partIndex == 4 ? handRot0 : handRot1;
        m = RotZ_(
            RotY_(TranslateRow1_(NormBasis_(partMatrices[faIdx]), -107f),
                  faTwist * 0.7f),
            handRot);
      }

      if (partIndex == 0) {
        var torsoDir = SafeNormalize_(m.Translation - p2[3]);
        shoulderBase = p2[3] + (m.Translation - p2[3]) + torsoDir * 15f;
        m.M41 = shoulderBase.X;
        m.M42 = shoulderBase.Y;
        m.M43 = shoulderBase.Z;
      } else if (partIndex == 1) {
        var r1 = GetRow_(partMatrices[0], 1);
        var r2 = GetRow_(partMatrices[0], 2);
        var tr = shoulderBase + r1 * -5f + r2 * -12.66f;
        m.M41 = tr.X;
        m.M42 = tr.Y;
        m.M43 = tr.Z;
      } else if (partIndex == 2 || partIndex == 5) {
        var sgn = partIndex == 5 ? -1f : 1f;
        var r0 = GetRow_(partMatrices[0], 0);
        var r1 = GetRow_(partMatrices[0], 1);
        var r2 = GetRow_(partMatrices[0], 2);
        var tr = shoulderBase + r0 * (61.236f * sgn) + r1 * -20f + r2 * -5.749f;
        m.M41 = tr.X;
        m.M42 = tr.Y;
        m.M43 = tr.Z;
      } else if (partIndex == 8 || partIndex == 11) {
        var sgn = partIndex == 11 ? -1f : 1f;
        var r0 = GetRow_(partMatrices[14], 0);
        var r1 = GetRow_(partMatrices[14], 1);
        var r2 = GetRow_(partMatrices[14], 2);
        var tr = partMatrices[14].Translation +
                 r0 * (30.8f * sgn) +
                 r1 * -32.5f +
                 r2 * 15.11f;
        m.M41 = tr.X;
        m.M42 = tr.Y;
        m.M43 = tr.Z;
      }

      partMatrices[partIndex] = m;
    }

    BuildPartMatrix(14);
    BuildPartMatrix(0);
    negTorsoRow1 = SafeNormalize_(-GetRow_(RotZ_(partMatrices[0], 90f), 1));
    BuildPartMatrix(1);
    for (var p = 2; p <= 13; ++p) {
      BuildPartMatrix(p);
    }
  }

  private static Vector3 ComputePole_(
      Vector3 spineVec,
      Vector3 twistVec,
      Vector3 origin,
      Vector3 limbVec,
      Vector3 endPoint,
      float swivelDeg,
      bool isArm) {
    var f = SafeNormalize_(spineVec);
    var binorm = SafeNormalize_(Vector3.Cross(twistVec, f));
    var up = SafeNormalize_(Vector3.Cross(f, binorm));
    var dir2 = SafeNormalize_(limbVec);
    var bin2 = SafeNormalize_(Vector3.Cross(up, dir2));
    up = SafeNormalize_(Vector3.Cross(bin2, dir2));

    var m = RotY_(FromBasis_(up, dir2, bin2, isArm ? Vector3.Zero : origin),
                  swivelDeg);
    var r1 = GetRow_(m, 1) * 200f;
    var r2 = GetRow_(m, 2) * 200f;
    Span<Vector3> candidates = [
        origin + r1 + r2,
        origin - r1 + r2,
        origin - r1 - r2,
        origin + r1 - r2,
    ];

    var best = 0;
    var bestDist = (endPoint - candidates[0]).LengthSquared();
    for (var c = 1; c < 4; ++c) {
      var dist = (endPoint - candidates[c]).LengthSquared();
      if (dist < bestDist) {
        bestDist = dist;
        best = c;
      }
    }

    return candidates[isArm
        ? (best == 3 ? 0 : best + 1)
        : (best == 0 ? 3 : best - 1)];
  }

  private static Vector3 SolveTwoBoneIk_(
      Vector3 pA,
      Vector3 pB,
      Vector3 pole,
      bool isLeg) {
    var c1 = isLeg ? 10560f : 1776f;
    var c2 = isLeg ? 36481f : 13225f;
    var fallback = isLeg ? 160f : 106f;

    var d2 = MathF.Max(0.001f, (pB - pA).LengthSquared());
    var t = (c1 + d2) / (2f * d2);
    var mid = pA + (pB - pA) * t;
    var r2 = c2 - (mid - pA).LengthSquared();
    var h = r2 <= 0f ? fallback : MathF.Sqrt(r2);

    var dir = SafeNormalize_(pB - pA);
    var perp = SafeNormalize_(pole - mid);
    var binorm = SafeNormalize_(Vector3.Cross(dir, perp));
    var ortho = SafeNormalize_(Vector3.Cross(dir, binorm));
    return mid - ortho * h;
  }

  private static Matrix4x4 LevelFootMatrix_(Matrix4x4 m, float footY) {
    var tHeight = footY <= 40f
        ? 1f
        : footY >= 140f
            ? 0f
            : 1f - (footY - 40f) * 0.01f;
    if (tHeight <= 0f) {
      return m;
    }

    var bestDeg = 0f;
    var bestVy = float.NegativeInfinity;
    for (var k = 0; k <= 12; ++k) {
      var deg = -80f + k * 10f;
      var mt = RotX_(m, deg);
      if (mt.M22 > bestVy) {
        bestVy = mt.M22;
        bestDeg = deg;
      }
    }

    var coarseBest = bestDeg;
    for (var k = -5; k <= 5; ++k) {
      var deg = coarseBest + k;
      var mt = RotX_(m, deg);
      if (mt.M22 > bestVy) {
        bestVy = mt.M22;
        bestDeg = deg;
      }
    }

    var fineBest = bestDeg;
    for (var k = -5; k <= 5; ++k) {
      var deg = fineBest + k * 0.3f;
      var mt = RotX_(m, deg);
      if (mt.M22 > bestVy) {
        bestVy = mt.M22;
        bestDeg = deg;
      }
    }

    return RotX_(m, bestDeg * tHeight);
  }

  private static Matrix4x4 RotX_(Matrix4x4 m, float deg)
    => Matrix4x4.CreateRotationX(deg * FinTrig.DEG_2_RAD) * m;

  private static Matrix4x4 RotY_(Matrix4x4 m, float deg)
    => Matrix4x4.CreateRotationY(deg * FinTrig.DEG_2_RAD) * m;

  private static Matrix4x4 RotZ_(Matrix4x4 m, float deg)
    => Matrix4x4.CreateRotationZ(deg * FinTrig.DEG_2_RAD) * m;

  private static Matrix4x4 TranslateRow0_(Matrix4x4 m, float d) {
    m.M41 += m.M11 * d;
    m.M42 += m.M12 * d;
    m.M43 += m.M13 * d;
    return m;
  }

  private static Matrix4x4 TranslateRow1_(Matrix4x4 m, float d) {
    m.M41 += m.M21 * d;
    m.M42 += m.M22 * d;
    m.M43 += m.M23 * d;
    return m;
  }

  private static Vector3 SafeNormalize_(Vector3 v) {
    var len = v.Length();
    return len > 1e-6f ? v / len : Vector3.UnitY;
  }

  private static float AcosDeg_(float c)
    => float.IsNaN(c)
        ? 0f
        : MathF.Acos(Math.Clamp(c, -1f, 1f)) / FinTrig.DEG_2_RAD;

  private static Vector3 GetRow_(Matrix4x4 m, int r) => r switch {
      0 => new Vector3(m.M11, m.M12, m.M13),
      1 => new Vector3(m.M21, m.M22, m.M23),
      2 => new Vector3(m.M31, m.M32, m.M33),
      _ => new Vector3(m.M41, m.M42, m.M43),
  };

  private static Matrix4x4 NormBasis_(Matrix4x4 m) {
    var r0 = SafeNormalize_(GetRow_(m, 0));
    var r1 = SafeNormalize_(GetRow_(m, 1));
    var r2 = SafeNormalize_(GetRow_(m, 2));
    return FromBasis_(r0, r1, r2, m.Translation);
  }

  private static Matrix4x4 FromBasis_(
      Vector3 r0,
      Vector3 r1,
      Vector3 r2,
      Vector3 tr)
    => new(r0.X, r0.Y, r0.Z, 0,
           r1.X, r1.Y, r1.Z, 0,
           r2.X, r2.Y, r2.Z, 0,
           tr.X, tr.Y, tr.Z, 1);
}

// https://wiki.cloudmodding.com/oot/F3DZEX2#Vertex_Structure
[BinarySchema]
public sealed partial class Vertex : IBinaryDeserializable {
  public Vector3s Position { get; } = new();

  private ushort padding_ = 0;

  public short U { get; set; }
  public short V { get; set; }

  [NumberFormat(SchemaNumberType.SN8)]
  public float NormalX { get; set; }

  [NumberFormat(SchemaNumberType.SN8)]
  public float NormalY { get; set; }

  [NumberFormat(SchemaNumberType.SN8)]
  public float NormalZ { get; set; }

  public byte Alpha { get; set; }
}

/// <summary>
///   It would be too convenient if this matched the order of the bones in the
///   TSTLT file. Thankfully, the order here is totally different.
/// 
///   These rotations are weird. They're degrees * 10, and are generally
///   rotations around the x axis but sometimes the y axis (the hands).
/// </summary>
[BinarySchema]
public sealed partial class Pose1 : IBinaryDeserializable {
  public short HeadRotation { get; set; }
  public short LeftForearmRotation { get; set; }
  public short LeftHandRotation { get; set; }
  public short RightForearmRotation { get; set; }
  public short RightHandRotation { get; set; }
  public short LeftUpperArmRotation { get; set; }
  public short RightUpperArmRotation { get; set; }
  public short LeftThighRotation { get; set; }
  public short RightThighRotation { get; set; }
  public short TorsoRotation { get; set; }
  public short HipRotation { get; set; }
}

/// <summary>
///   Seems to be positions for inverse kinematics.
///
///   The root is placed at the set position, and the other bones will try to
///   point towards whichever position is set for them.
/// 
///   Notably, when fiddling with these values in memory, some bones impact the
///   rotations of other bones.
///
///   First axis is right+/left-, second axis is up+/down-, third is towards
///   screen+/away from screen-.
/// 
///   Some of these have values set, but don't visibly affect anything when
///   changed.
/// </summary>
[BinarySchema]
public sealed partial class Pose2 : IBinaryDeserializable {
  public Vector3s Root { get; } = new();
  public Vector3s Unk0 { get; } = new();

  // Impacts only the torso and up
  public Vector3s Torso { get; } = new();

  // Impacts torso as well
  public Vector3s Hip { get; } = new();

  public Vector3s Unk1 { get; } = new();
  public Vector3s Unk2 { get; } = new();
  public Vector3s Unk3 { get; } = new();
  public Vector3s Unk4 { get; } = new();
  public Vector3s Unk5 { get; } = new();
  public Vector3s Unk6 { get; } = new();
  public Vector3s Unk7 { get; } = new();
  public Vector3s Unk8 { get; } = new();

  // Impacts all of the left leg
  public Vector3s LeftFoot { get; } = new();

  // Impacts all of the right leg
  public Vector3s RightFoot { get; } = new();
}

/// <summary>
///   Seems to also be positions for inverse kinematics? Either that or
///   normals.
/// 
///   The reason why I wonder if this is normals is because the order and
///   signs of the axes are screwy compared to the other one.
/// 
///   First axis is is up+/down-, second is left+/right-, third is towards
///   screen+/away from screen-.
/// </summary>
[BinarySchema]
public sealed partial class Pose3 : IBinaryDeserializable {
  public Vector3s Head { get; } = new();
  public Vector3s LeftHand { get; } = new();
  public Vector3s RightHand { get; } = new();
}