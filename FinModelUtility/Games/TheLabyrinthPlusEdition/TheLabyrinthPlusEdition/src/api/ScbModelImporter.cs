using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using fin.animation.keyframes;
using fin.animation.types.vector3;
using fin.data.dictionaries;
using fin.image;
using fin.io;
using fin.math.rotations;
using fin.math.transform;
using fin.model;
using fin.model.impl;
using fin.model.io;
using fin.model.io.importers;
using fin.model.util;
using fin.util.sets;
using fin.util.strings;

using schema.text.reader;

using tlpe.scb;

namespace tlpe.api;

public sealed record ScbModelFileBundle(
    IReadOnlyTreeFile ScbFile,
    IReadOnlyTreeFile BallsFile,
    IReadOnlyTreeDirectory TexturesDir)
    : IModelFileBundle<ScbModelFileBundle, ScbModelImporter> {
  public IReadOnlyTreeFile MainFile => this.ScbFile;
}

public sealed class ScbModelImporter : IModelImporter<ScbModelImporter, ScbModelFileBundle> {
  // TheLabyrinth.exe (0x0042CB72) multiplies StartFrame/EndFrame by 33 ms.
  private const float MS_PER_FRAME_ = 33f;

  public IModel Import(ScbModelFileBundle fileBundle) {
    var scb = fileBundle.ScbFile.ReadNew<Scb>();

    var files = fileBundle.ScbFile.AsFileSet();
    var finModel = new ModelImpl {
        FileBundle = fileBundle,
        Files = files
    };

    var allBallAttributes = ReadAllBallAttributes_(fileBundle.BallsFile);
    var ballAttributesByGeometry
        = allBallAttributes
            .ToListDictionary(a => a.Geometry?.ToLower() ?? "ball.scb");

    var material1TextureFiles = new List<IReadOnlyTreeFile>();
    if (ballAttributesByGeometry.TryGetList(
            fileBundle.ScbFile.Name.ToString().ToLower(),
            out var matchingBallAttributes)) {
      foreach (var ballAttributes in matchingBallAttributes) {
        if (ballAttributes.Texture != null) {
          var textureFile = fileBundle.TexturesDir.AssertGetExistingFile(
              ballAttributes.Texture);
          material1TextureFiles.Add(textureFile);
        }
      }
    }

    var materialById = new Dictionary<uint, IReadOnlyMaterial>();

    foreach (var scbSection in scb.Sections) {
      if (scbSection is MaterialSection materialSection) {
        var id = materialSection.Id;

        var textureFiles = new List<IReadOnlyTreeFile>();
        var textureName = materialSection.TextureName;
        if (textureName.Length > 0) {
          var textureFile = fileBundle.ScbFile.AssertGetParent()
                                      .AssertGetExistingFile(textureName);
          textureFiles.Add(textureFile);
        }

        if (id == 1) {
          textureFiles.AddRange(material1TextureFiles);
        }

        var textures = textureFiles
                       .Select(textureFile => {
                         var image = FinImage.FromFile(textureFile);
                         var finTexture
                             = finModel.MaterialManager.CreateTexture(image);
                         finTexture.Name
                             = textureFile.NameWithoutExtension.ToString();
                         finTexture.WrapModeU
                             = finTexture.WrapModeV = WrapMode.REPEAT;
                         return finTexture;
                       })
                       .ToArray();

        var finMaterial = finModel.MaterialManager.AddStandardMaterial();
        finMaterial.Name = materialSection.Name;
        finMaterial.DiffuseTexture = textures.FirstOrDefault();

        materialById[id] = finMaterial;
      }
    }

    finModel.Skeleton.Root.Transform.SetRotationDegrees(-90, 0, 0);

    var finSkin = finModel.Skin;

    IBone? currentBone = null;
    IReadOnlyBoneWeights? currentBoneWeights = null;

    var finBoneByName = new CaseInvariantStringDictionary<IBone>();
    var animatedJoints
        = new List<(IBone Bone, JointSection Joint, AnimationSection?[] Channels)>();
    AnimationSection?[]? currentChannels = null;

    foreach (var scbSection in scb.Sections) {
      switch (scbSection) {
        case JointSection joint: {
          if (!finBoneByName.TryGetValue(joint.ParentName,
                                         out var parentBone)) {
            parentBone = finModel.Skeleton.Root;
          }

          currentBone = parentBone.AddChild(AdjustVector3_(joint.Translation));
          currentBone.Transform.LocalRotation
              = ConvertRotationToQuaternion_(joint.Rotation);
          currentBone.Transform.LocalScale = AdjustVector3_(joint.Scale);
          currentBone.Name = joint.Name;

          finBoneByName[currentBone.Name] = currentBone;

          currentChannels = new AnimationSection?[9];
          animatedJoints.Add((currentBone, joint, currentChannels));

          currentBoneWeights
              = finModel.Skin.GetOrCreateBoneWeights(
                  VertexSpace.RELATIVE_TO_BONE,
                  currentBone);

          break;
        }
        case AnimationSection animationSection: {
          var channelIndex = (uint) animationSection.ChannelType;
          if (currentChannels != null && channelIndex < currentChannels.Length) {
            currentChannels[channelIndex] = animationSection;
          }

          break;
        }
        case MeshSection meshSection: {
          var finMesh = finSkin.AddMesh();
          finMesh.Name = currentBone?.Name;


          var scbVertices = meshSection.Vertices;
          var finVertices = new IReadOnlyVertex[scbVertices.Length];
          for (var i = 0; i < scbVertices.Length; ++i) {
            var scbVertex = scbVertices[i];

            var finVertex
                = finSkin.AddVertex(AdjustVector3_(scbVertex.Position));
            finVertex.SetLocalNormal(AdjustVector3_(scbVertex.Normal));
            finVertex.SetUv(0, AdjustVector2_(scbVertex.Uv0));
            finVertex.SetUv(1, AdjustVector2_(scbVertex.Uv1));

            if (currentBoneWeights != null) {
              finVertex.SetBoneWeights(currentBoneWeights);
            }

            finVertices[scbVertices.Length - 1 - i] = finVertex;
          }

          var trianglesByMaterial
              = meshSection.Faces
                           .ToListDictionary(
                               f => f.MaterialId,
                               f => {
                                 var v0 = finVertices[f.Vertex0];
                                 var v1 = finVertices[f.Vertex1];
                                 var v2 = finVertices[f.Vertex2];
                                 return (v0, v1, v2);
                               });

          foreach (var materialId in trianglesByMaterial.Keys) {
            var finPrimitive = finMesh.AddTriangles(
                (IReadOnlyList<(IReadOnlyVertex, IReadOnlyVertex,
                    IReadOnlyVertex)>) trianglesByMaterial[materialId]);
            finPrimitive.SetMaterial(materialById[materialId]);
            finPrimitive.SetVertexOrder(VertexOrder.COUNTER_CLOCKWISE);
          }

          break;
        }
      }
    }

    BuildAnimation_(finModel, scb, animatedJoints);

    return finModel;
  }

  private static void BuildAnimation_(
      ModelImpl finModel,
      Scb scb,
      IReadOnlyList<(IBone Bone, JointSection Joint, AnimationSection?[] Channels)>
          animatedJoints) {
    if (!animatedJoints.Any(j => j.Channels.Any(c => c is { Keyframes.Length: > 0 }))) {
      return;
    }

    var startMs = (int) (scb.StartFrame * MS_PER_FRAME_);
    var maxFrame = scb.EndFrame > scb.StartFrame
        ? (float) (scb.EndFrame - scb.StartFrame)
        : 0f;
    foreach (var (_, _, channels) in animatedJoints) {
      foreach (var channel in channels) {
        if (channel == null) {
          continue;
        }

        foreach (var kf in channel.Keyframes) {
          maxFrame = Math.Max(maxFrame, (kf.TimeMs - startMs) / MS_PER_FRAME_);
        }
      }
    }

    var frameCount = Math.Max(1, (int) MathF.Floor(maxFrame) + 1);

    var finAnimation = finModel.AnimationManager.AddAnimation();
    finAnimation.Name = "animation";
    finAnimation.FrameRate = scb.FrameRate > 0 ? scb.FrameRate : 30f;
    finAnimation.FrameCount = frameCount;

    foreach (var (bone, joint, channels) in animatedJoints) {
      if (!channels.Any(c => c is { Keyframes.Length: > 0 })) {
        continue;
      }

      var boneTracks = finAnimation.GetOrCreateBoneTracks(bone);

      PopulateVector3Track_(
          boneTracks,
          startMs,
          frameCount,
          joint.Translation,
          channels[(int) AnimationChannelType.TRANSLATION_X],
          channels[(int) AnimationChannelType.TRANSLATION_Y],
          channels[(int) AnimationChannelType.TRANSLATION_Z],
          (t, cx, cy, cz) => t.UseSeparateTranslationKeyframesWithTangents(cx, cy, cz),
          (t, cx, cy, cz) => t.UseSeparateTranslationKeyframes(cx, cy, cz));

      PopulateRotationTrack_(
          boneTracks,
          startMs,
          frameCount,
          joint.Rotation,
          channels[(int) AnimationChannelType.ROTATION_X],
          channels[(int) AnimationChannelType.ROTATION_Y],
          channels[(int) AnimationChannelType.ROTATION_Z]);

      PopulateVector3Track_(
          boneTracks,
          startMs,
          frameCount,
          joint.Scale,
          channels[(int) AnimationChannelType.SCALE_X],
          channels[(int) AnimationChannelType.SCALE_Y],
          channels[(int) AnimationChannelType.SCALE_Z],
          (t, cx, cy, cz) => t.UseSeparateScaleKeyframesWithTangents(cx, cy, cz),
          (t, cx, cy, cz) => t.UseSeparateScaleKeyframes(cx, cy, cz));
    }
  }

  private static void PopulateVector3Track_(
      IBoneTracks boneTracks,
      int startMs,
      int frameCount,
      Vector3 restValue,
      AnimationSection? xChannel,
      AnimationSection? yChannel,
      AnimationSection? zChannel,
      Func<IBoneTracks, int, int, int, ISeparateVector3Keyframes<KeyframeWithTangents<float>>>
          useWithTangents,
      Func<IBoneTracks, int, int, int, ISeparateVector3Keyframes<Keyframe<float>>>
          useSampled) {
    AnimationSection?[] axisChannels = [xChannel, yChannel, zChannel];
    if (!axisChannels.Any(c => c is { Keyframes.Length: > 0 })) {
      return;
    }

    var needsResampling = axisChannels.Any(
        c => c is { Keyframes.Length: > 0 } &&
             (c.ExtrapPre == AnimationExtrapType.CYCLE ||
              c.ExtrapPost == AnimationExtrapType.CYCLE ||
              c.Keyframes.Any(kf => kf.TimeMs < startMs)));

    if (needsResampling) {
      var sampled = useSampled(
          boneTracks,
          xChannel is { Keyframes.Length: > 0 } ? frameCount : 0,
          yChannel is { Keyframes.Length: > 0 } ? frameCount : 0,
          zChannel is { Keyframes.Length: > 0 } ? frameCount : 0);
      float[] restComponents = [restValue.X, restValue.Y, restValue.Z];
      for (var axisIndex = 0; axisIndex < axisChannels.Length; ++axisIndex) {
        var channel = axisChannels[axisIndex];
        if (channel is not { Keyframes.Length: > 0 }) {
          continue;
        }

        var axis = sampled.Axes[axisIndex];
        for (var frame = 0; frame < frameCount; ++frame) {
          var timeMs = startMs + (int) MathF.Round(frame * MS_PER_FRAME_);
          axis.Add(new Keyframe<float>(
              frame,
              EvaluateChannel_(channel, timeMs, restComponents[axisIndex])));
        }
      }

      return;
    }

    var withTangents = useWithTangents(
        boneTracks,
        xChannel?.Keyframes.Length ?? 0,
        yChannel?.Keyframes.Length ?? 0,
        zChannel?.Keyframes.Length ?? 0);

    for (var axisIndex = 0; axisIndex < axisChannels.Length; ++axisIndex) {
      var channel = axisChannels[axisIndex];
      if (channel is not { Keyframes.Length: > 0 }) {
        continue;
      }

      var axis = withTangents.Axes[axisIndex];
      var keyframes = channel.Keyframes;
      for (var i = 0; i < keyframes.Length; ++i) {
        var kf = keyframes[i];
        var frame = (kf.TimeMs - startMs) / MS_PER_FRAME_;

        switch (channel.InterpType) {
          case AnimationInterpType.HERMITE: {
            var dtIn = i > 0 ? (kf.TimeMs - keyframes[i - 1].TimeMs) / MS_PER_FRAME_ : 0f;
            var dtOut = i + 1 < keyframes.Length
                ? (keyframes[i + 1].TimeMs - kf.TimeMs) / MS_PER_FRAME_
                : 0f;
            axis.Add(new KeyframeWithTangents<float>(
                frame,
                kf.Value,
                dtIn > 0 ? kf.InTangent / dtIn : 0f,
                dtOut > 0 ? kf.OutTangent / dtOut : 0f));
            break;
          }
          case AnimationInterpType.CONSTANT: {
            var valueIn = i == 0 ? kf.Value : keyframes[i - 1].Value;
            axis.Add(new KeyframeWithTangents<float>(
                frame,
                valueIn,
                kf.Value,
                null,
                null));
            break;
          }
          default: {
            axis.Add(new KeyframeWithTangents<float>(frame, kf.Value, null));
            break;
          }
        }
      }
    }
  }

  private static void PopulateRotationTrack_(
      IBoneTracks boneTracks,
      int startMs,
      int frameCount,
      Vector3 restRotation,
      AnimationSection? xChannel,
      AnimationSection? yChannel,
      AnimationSection? zChannel) {
    if (xChannel is not { Keyframes.Length: > 0 } &&
        yChannel is not { Keyframes.Length: > 0 } &&
        zChannel is not { Keyframes.Length: > 0 }) {
      return;
    }

    var rotationTrack = boneTracks.UseCombinedQuaternionKeyframes(frameCount);
    for (var frame = 0; frame < frameCount; ++frame) {
      var timeMs = startMs + (int) MathF.Round(frame * MS_PER_FRAME_);
      var rx = EvaluateChannel_(xChannel, timeMs, restRotation.X);
      var ry = EvaluateChannel_(yChannel, timeMs, restRotation.Y);
      var rz = EvaluateChannel_(zChannel, timeMs, restRotation.Z);
      rotationTrack.SetKeyframe(frame, ConvertRotationToQuaternion_(new Vector3(rx, ry, rz)));
    }
  }

  private static float EvaluateChannel_(
      AnimationSection? channel,
      int timeMs,
      float fallback) {
    if (channel is not { Keyframes.Length: > 0 }) {
      return fallback;
    }

    var keyframes = channel.Keyframes;
    var first = keyframes[0];
    var last = keyframes[^1];

    if (timeMs < first.TimeMs) {
      if (channel.ExtrapPre != AnimationExtrapType.CYCLE ||
          last.TimeMs == first.TimeMs) {
        return first.Value;
      }

      var span = last.TimeMs - first.TimeMs;
      timeMs = last.TimeMs - (last.TimeMs - timeMs) % span;
    } else if (timeMs >= last.TimeMs) {
      if (channel.ExtrapPost != AnimationExtrapType.CYCLE ||
          last.TimeMs == first.TimeMs) {
        return last.Value;
      }

      var span = last.TimeMs - first.TimeMs;
      timeMs = first.TimeMs + (timeMs - first.TimeMs) % span;
    }

    for (var i = 0; i + 1 < keyframes.Length; ++i) {
      var k0 = keyframes[i];
      var k1 = keyframes[i + 1];
      if (timeMs < k0.TimeMs || timeMs >= k1.TimeMs) {
        continue;
      }

      if (channel.InterpType == AnimationInterpType.CONSTANT ||
          k1.TimeMs == k0.TimeMs) {
        return k0.Value;
      }

      var u = (float) (timeMs - k0.TimeMs) / (k1.TimeMs - k0.TimeMs);
      if (channel.InterpType == AnimationInterpType.HERMITE) {
        var u2 = u * u;
        var u3 = u2 * u;
        return (2 * u3 - 3 * u2 + 1) * k0.Value +
               (-2 * u3 + 3 * u2) * k1.Value +
               (u3 - 2 * u2 + u) * k0.OutTangent +
               (u3 - u2) * k1.InTangent;
      }

      return k0.Value + u * (k1.Value - k0.Value);
    }

    return last.Value;
  }

  private class BallAttributes {
    public string Id { get; set; }
    public string? Geometry { get; set; }
    public string? Texture { get; set; }
    public bool MapFromFile { get; set; }
    public bool NoEnvMap { get; set; }
  }

  private static Vector2 AdjustVector2_(Vector2 input)
    => input with { Y = 1 - input.Y };

  private static Vector3 AdjustVector3_(Vector3 input) => input;

  private static Quaternion ConvertRotationToQuaternion_(Vector3 input)
    => input.CreateZyxRadians();

  private static IList<BallAttributes> ReadAllBallAttributes_(
      IReadOnlyTreeFile file) {
    using var tr = new SchemaTextReader(file.OpenRead());

    var allAttributes = new List<BallAttributes>();

    BallAttributes currentAttributes = default!;
    while (!tr.Eof) {
      var line = tr.ReadLine().Trim();

      if (line.StartsWith('[')) {
        var id = line[1..].SubstringUpTo(']');
        currentAttributes = new BallAttributes { Id = id };
        allAttributes.Add(currentAttributes);
      } else {
        var equalsParts = line.Split('=');
        if (equalsParts.Length > 1) {
          var before = equalsParts[0].Trim();
          var after = equalsParts[1].Trim();

          switch (before) {
            case "Geometry": {
              currentAttributes.Geometry = after;
              break;
            }
            case "MapFromFile": {
              currentAttributes.MapFromFile = after == "1";
              break;
            }
            case "NoEnvMap": {
              currentAttributes.NoEnvMap = after == "1";
              break;
            }
            case "Texture": {
              currentAttributes.Texture = after;
              break;
            }
          }
        }
      }
    }

    return allAttributes;
  }
}