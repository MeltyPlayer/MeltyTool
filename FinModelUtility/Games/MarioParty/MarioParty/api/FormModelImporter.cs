using System.Numerics;

using fin.animation.keyframes;
using fin.animation.types;
using fin.color;
using fin.data.dictionaries;
using fin.data.lazy;
using fin.data.queues;
using fin.io;
using fin.math.rotations;
using fin.math.transform;
using fin.model;
using fin.model.impl;
using fin.model.io;
using fin.model.io.importers;
using fin.model.util;
using fin.util.enumerables;

using mp64.schema;
using mp64.schema.form;

using schema.binary;

namespace mp64.api;

public sealed record FormModelFileBundle(
    IReadOnlyTreeFile MainFile,
    IReadOnlyTreeFile[] MtnxFiles)
    : IModelFileBundle<FormModelFileBundle, FormModelImporter> {
  public IEnumerable<IReadOnlyStandaloneFile> Files
    => this.MainFile.Yield().Concat(this.MtnxFiles);
}

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/PartyPlanner64/PartyPlanner64/blob/980d043217823d0e5901ee93d3a50e36f728db10/packages/lib/models/FormToThreeJs.ts
/// </summary>
public sealed class FormModelImporter
    : IModelImporter<FormModelImporter, FormModelFileBundle> {
  public IModel Import(FormModelFileBundle fileBundle) {
    var form = fileBundle.MainFile.ReadNew<Form>(Endianness.BigEndian);
    var mtnxes = fileBundle.MtnxFiles
                           .Select(f => (f.NameWithoutExtension.ToString(),
                                         f.ReadNew<Mtnx>(Endianness.BigEndian)))
                           .ToArray();

    var model = new ModelImpl {
        FileBundle = fileBundle,
        Files = fileBundle.Files.ToHashSet(),
    };

    var formChunks = form.Chunks.Select(c => c.Impl.Data).ToArray();

    var attributes
        = formChunks.OfType<Atr1Data>().SingleOrDefault()?.Attributes ?? [];
    var bmp1s = formChunks.OfType<Bmp1Data>().ToArray();
    var pal1ByGlobalIndex
        = formChunks.OfType<Pal1Data>().ToDictionary(p => p.GlobalIndex);
    var bmpImageByGlobalIndex
        = bmp1s.Select(b => (b, b.ToImage(pal1ByGlobalIndex)))
               .ToDictionary(t => t.b.GlobalIndex, t => t.Item2);

    var col1 = formChunks.OfType<Col1Data>().SingleOrDefault();
    var colors = col1?.Colors ?? [];
    var mat1 = formChunks.OfType<Mat1Data>().SingleOrDefault();
    var materials = mat1?.Materials ?? [];

    var colorByMaterialIndex
        = materials.Select(m => colors[m.ColorIndex]).ToArray();

    var lazyFinMaterials
        = new LazyDictionary<(int attributeIndex, int materialIndex),
            IReadOnlyMaterial>(tuple => {
          var (attributeIndex, materialIndex) = tuple;

          var color = colorByMaterialIndex[materialIndex];

          if (attributeIndex != -1) {
            var attribute = attributes[attributeIndex];
            var image = bmpImageByGlobalIndex[attribute.BmpGlobalIndex];
            var (material, texture)
                = model.MaterialManager
                       .AddSimpleTextureMaterialFromImage(
                           image);
            texture.WrapModeU = attribute.XBehavior switch {
                WrapBehavior.MIRRORED_REPEAT => WrapMode
                    .MIRROR_REPEAT,
                WrapBehavior.REPEAT => WrapMode
                    .REPEAT,
                WrapBehavior.CLAMP => WrapMode
                    .CLAMP,
            };
            texture.WrapModeV = attribute.YBehavior switch {
                WrapBehavior.MIRRORED_REPEAT => WrapMode
                    .MIRROR_REPEAT,
                WrapBehavior.REPEAT => WrapMode
                    .REPEAT,
                WrapBehavior.CLAMP => WrapMode
                    .CLAMP,
            };

            material.DiffuseColor = color.ToSystemColor();
            material.Shininess = 0;
            return material;
          } else {
            var material
                = model.MaterialManager.AddColorMaterial(color.ToSystemColor());
            material.Shininess = 0;
            return material;
          }
        });

    var obj1 = formChunks.OfType<Obj1Data>().SingleOrDefault();
    var objects = obj1?.Objects.ToArray() ?? [];
    var objByGlobalIndex
        = obj1?.Objects.ToDictionary(o => o.GlobalIndex) ??
          [];

    var fac1 = formChunks.OfType<Fac1Data>().SingleOrDefault();
    var allFaces = fac1?.Faces ?? [];

    var skl1ByGlobalIndex = formChunks.OfType<Skl1Data>().ToDictionary(s => s.GlobalIndex);

    var vtx1 = formChunks.OfType<Vtx1Data>().SingleOrDefault();
    var allVertices = vtx1?.Vertices ?? [];

    var strg = formChunks.OfType<StrgData>().SingleOrDefault();
    var allStrings = strg?.Strings ?? [];

    var vertexScale = vtx1?.Scale ?? 1;
    var lazyVertices
        = new LazyDictionary<(ushort vtxI, short materialIndex, Vector2 uv,
            IReadOnlyBoneWeights
            boneWeights),
            IReadOnlyVertex>(tuple => {
          var (vtxI, materialIndex, uv, boneWeights) = tuple;
          var v = allVertices[vtxI];
          var vertex
              = model.Skin.AddVertex(v.Position.AsVector3() * vertexScale);
          vertex.SetLocalNormal(Vector3.Normalize(v.Normal.AsVector3()));
          vertex.SetUv(uv);

          if (materialIndex != -1) {
            vertex.SetColor(colorByMaterialIndex[materialIndex]);
          }

          vertex.SetBoneWeights(boneWeights);

          return vertex;
        });

    var boneByGlobalIndex = new Dictionary<ushort, IReadOnlyBone>();

    var globalIndexByWeirdIndex = objects.OfType<Object0x3d>()
                                         .Select(o => o.GlobalIndex)
                                         .ToArray();

    void AddObject(IBone parentBone, ushort currentGlobalIndex) {
      var obj = objByGlobalIndex[currentGlobalIndex];
      var transform = obj.Transform;

      IBone bone = parentBone;
      if (transform != null) {
        bone = parentBone.AddChild(transform.Position);
        bone.Transform.SetRotationDegrees(transform.Rotation);
        bone.Transform.SetScale(transform.Scale);

        boneByGlobalIndex[currentGlobalIndex] = bone;
      }

      var name = allStrings[currentGlobalIndex];
      bone.Name = name;

      switch (obj) {
        case Object0x10 obj0x10: {
          var skl1 = skl1ByGlobalIndex[obj0x10.SkeletonGlobalIndex];
          AddSkl(bone, skl1);
          break;
        }
        case Object0x3a obj0x3a: {
          var skin = model.Skin;
          var mesh = skin.AddMesh();
          mesh.Name = name;
          var boneWeights
              = skin.GetOrCreateBoneWeights(VertexSpace.RELATIVE_TO_BONE, bone);
          var faces = allFaces.AsSpan(obj0x3a.FaceIndex, obj0x3a.FaceCount);
          foreach (var face in faces) {
            var vertices
                = face.VtxEntries
                      .Select(v => lazyVertices[
                                  (v.VertexIndex, v.MaterialIndex, v.Uv,
                                   boneWeights)])
                      .ToArray();

            IPrimitive primitive;
            if (vertices.Length == 3) {
              primitive = mesh.AddTriangles(vertices);
            } else {
              primitive = mesh.AddQuads(vertices);
            }

            primitive.SetMaterial(
                lazyFinMaterials[(face.AtrIndex, face.MaterialIndex)]);
            primitive.SetVertexOrder(VertexOrder.COUNTER_CLOCKWISE);
          }

          break;
        }
        case Object0x3d obj0x3d: {
          foreach (var child in obj0x3d.Children) {
            AddObject(bone, child);
          }
          break;
        }
      }
    }

    void AddSkl(IBone parentBone, Skl1Data skl)
      => AddSklBone(parentBone, skl, 0);

    void AddSklBone(IBone parentBone, Skl1Data skl, int boneIndex) {
      var sklBone = skl.Bones[boneIndex];

      var transform = sklBone.Transform;
      var bone = parentBone.AddChild(transform.Position);
      bone.Transform.SetRotationDegrees(transform.Rotation);
      bone.Transform.SetScale(transform.Scale);

      AddObject(parentBone, sklBone.ObjGlobalIndex);

      if (sklBone.IsParentNode != 0) {
        AddSklBone(bone, skl, boneIndex + 1);
      }
      if (sklBone.NextSiblingRelativeIndex != 0) {
        AddSklBone(parentBone,
                   skl,
                   boneIndex + sklBone.NextSiblingRelativeIndex);
      }
    }

    AddObject(model.Skeleton.Root, 0);

    foreach (var (mtnxName, mtnx) in mtnxes) {
      IListDictionary<ushort, MtnxTrackData> mtnxTrackByObj;
      try {
        mtnxTrackByObj
            = mtnx.Tracks.Select(t => t.Data)
                  .ToListDictionary(t => globalIndexByWeirdIndex[
                                        t.WeirdObjIndex]);
      } catch {
        continue;
      }

      var animation = model.AnimationManager.AddAnimation();
      animation.Name = mtnxName;
      animation.FrameRate = 60;
      animation.FrameCount = mtnx.FrameCount;
      // MTNX clamps to the last keyframe until FrameCount (not back-interpolating to frame 0)
      // and interpolates rotation angles directly without nearest-angle wrapping.
      animation.UseLoopingInterpolation = false;
      animation.DisableNearestRotationFix = true;

      foreach (var (globalIndex, mtnxTracks) in mtnxTrackByObj.GetPairs()) {
        var boneTracks
            = animation.GetOrCreateBoneTracks(boneByGlobalIndex[globalIndex]);

        MtnxTrackData? FindTrack(MtnxTrackType type, MtnxDimension dim)
          => mtnxTracks.Find(t => t.Type == type && t.Dimension == dim);

        static void PopulateAxes<TAxes>(
            ISeparateAxesKeyframes<KeyframeWithTangents<float>, float, TAxes>
                keyframes,
            MtnxTrackData?[] tracks,
            float scale = 1) {
          for (var axis = 0; axis < tracks.Length; ++axis) {
            var track = tracks[axis];
            if (track == null) {
              continue;
            }

            var axisKeyframes = keyframes.Axes[axis];
            foreach (var (frame, value, tangentIn, tangentOut) in
                     track.Keyframes) {
              axisKeyframes.SetKeyframe(frame,
                                        value * scale,
                                        tangentIn * scale,
                                        tangentOut * scale);
            }
          }
        }

        var posX = FindTrack(MtnxTrackType.POSITION, MtnxDimension.X);
        var posY = FindTrack(MtnxTrackType.POSITION, MtnxDimension.Y);
        var posZ = FindTrack(MtnxTrackType.POSITION, MtnxDimension.Z);
        if (posX != null || posY != null || posZ != null) {
          PopulateAxes(
              boneTracks.UseSeparateTranslationKeyframesWithTangents(
                  posX?.Keyframes.Length ?? 0,
                  posY?.Keyframes.Length ?? 0,
                  posZ?.Keyframes.Length ?? 0),
              [posX, posY, posZ]);
        }

        var rotX = FindTrack(MtnxTrackType.ROTATION, MtnxDimension.X);
        var rotY = FindTrack(MtnxTrackType.ROTATION, MtnxDimension.Y);
        var rotZ = FindTrack(MtnxTrackType.ROTATION, MtnxDimension.Z);
        if (rotX != null || rotY != null || rotZ != null) {
          PopulateAxes(
              boneTracks.UseSeparateEulerRadiansKeyframesWithTangents(
                  rotX?.Keyframes.Length ?? 0,
                  rotY?.Keyframes.Length ?? 0,
                  rotZ?.Keyframes.Length ?? 0),
              [rotX, rotY, rotZ],
              FinTrig.DEG_2_RAD);
        }

        var scaleX = FindTrack(MtnxTrackType.SCALE, MtnxDimension.X);
        var scaleY = FindTrack(MtnxTrackType.SCALE, MtnxDimension.Y);
        var scaleZ = FindTrack(MtnxTrackType.SCALE, MtnxDimension.Z);
        if (scaleX != null || scaleY != null || scaleZ != null) {
          PopulateAxes(
              boneTracks.UseSeparateScaleKeyframesWithTangents(
                  scaleX?.Keyframes.Length ?? 0,
                  scaleY?.Keyframes.Length ?? 0,
                  scaleZ?.Keyframes.Length ?? 0),
              [scaleX, scaleY, scaleZ]);
        }
      }
    }

    return model;
  }
}