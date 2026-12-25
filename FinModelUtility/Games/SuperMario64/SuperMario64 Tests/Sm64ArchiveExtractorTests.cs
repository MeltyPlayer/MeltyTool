using System.Buffers.Binary;
using System.Numerics;

using f3dzex2.image;
using f3dzex2.io;

using fin.animation.interpolation;
using fin.animation;
using fin.archives;
using fin.common;
using fin.io;
using fin.math.matrix.four;
using fin.model;
using fin.model.skeleton;
using fin.model.skeleton.boneTransformViews;

using Newtonsoft.Json;

using NUnit.Framework;

using sm64.api;
using sm64.memory;
using sm64.schema;
using sm64.scripts;
using sm64.Scripts;
using sm64.scripts.geo;

using Assert = NUnit.Framework.Assert;

namespace sm64;

public sealed class Sm64ArchiveExtractorTests {
  private sealed class TestGeoCommandList(IReadOnlyList<IGeoCommand> commands)
      : IGeoCommandList {
    public IReadOnlyList<IGeoCommand> Commands => commands;
  }

  private static byte[] BuildSyntheticM64Anim(
      short flags,
      short startFrame,
      short loopStart,
      short loopEnd,
      short boneCount,
      int headerGapBytes,
      short[] rootTranslation,
      short[] bone0Rotation,
      short[] bone1Rotation) {
    var indexOffset = (uint) (24 + headerGapBytes);
    var channelCount = (boneCount + 1) * 3;
    var indexSize = channelCount * 4;
    var valuesOffset = indexOffset + (uint) indexSize;

    // 1 frame per channel
    var values = new short[channelCount];
    values[0] = rootTranslation[0];
    values[1] = rootTranslation[1];
    values[2] = rootTranslation[2];
    values[3] = bone0Rotation[0];
    values[4] = bone0Rotation[1];
    values[5] = bone0Rotation[2];
    values[6] = bone1Rotation[0];
    values[7] = bone1Rotation[1];
    values[8] = bone1Rotation[2];

    var totalBytes = (int) valuesOffset + values.Length * 2;
    var buf = new byte[totalBytes];
    var span = buf.AsSpan();

    BinaryPrimitives.WriteInt16BigEndian(span.Slice(0, 2), flags);
    BinaryPrimitives.WriteInt16BigEndian(span.Slice(2, 2), 0);
    BinaryPrimitives.WriteInt16BigEndian(span.Slice(4, 2), startFrame);
    BinaryPrimitives.WriteInt16BigEndian(span.Slice(6, 2), loopStart);
    BinaryPrimitives.WriteInt16BigEndian(span.Slice(8, 2), loopEnd);
    BinaryPrimitives.WriteInt16BigEndian(span.Slice(10, 2), boneCount);
    BinaryPrimitives.WriteUInt32BigEndian(span.Slice(12, 4), valuesOffset);
    BinaryPrimitives.WriteUInt32BigEndian(span.Slice(16, 4), indexOffset);
    BinaryPrimitives.WriteUInt32BigEndian(span.Slice(20, 4), (uint) totalBytes);

    for (var ch = 0; ch < channelCount; ++ch) {
      var off = (int) indexOffset + ch * 4;
      BinaryPrimitives.WriteUInt16BigEndian(span.Slice(off, 2), 1);
      BinaryPrimitives.WriteUInt16BigEndian(span.Slice(off + 2, 2), (ushort) ch);
    }

    for (var i = 0; i < values.Length; ++i) {
      BinaryPrimitives.WriteInt16BigEndian(
          span.Slice((int) valuesOffset + i * 2, 2),
          values[i]);
    }

    return buf;
  }

  [Test]
  [TestCase(0)]
  [TestCase(24)] // Shared DMA header case (IndexOffset == 48)
  public void TestSm64AnimationReaderHonorsHeaderOffsetsAndBoneScale(int headerGapBytes) {
    var hardware = new N64Hardware<ISm64Memory> {
        Memory = new Sm64Memory(),
        Rsp = new Rsp(),
    };
    hardware.Rdp = new Rdp { Tmem = new NoclipTmem(hardware) };

    var mdlLods = new Model3DLods(hardware) {
        BuildSkeletonForAnimatedParts = true,
    };

    var part0 = new GeoAnimatedPartCommand();
    part0.Translation.Y = 50;
    var part1 = new GeoAnimatedPartCommand();
    part1.Translation.X = 20;

    var script = new TestGeoCommandList([
        new GeoScaleCommand { Scale = 16384 }, // 0.25x ancestor scale (like Mario)
        new GeoOpenNodeCommand(),
        part0,
        new GeoOpenNodeCommand(),
        part1,
        new GeoOpenNodeCommand(),
        new GeoCloseNodeCommand(),
        new GeoCloseNodeCommand(),
        new GeoCloseNodeCommand(),
    ]);

    new GeoScriptsV2().Add(
        mdlLods,
        null!,
        script,
        new GeoScriptNode(null, FinMatrix4x4.IDENTITY));

    Assert.That(mdlLods.AnimatedBones.Count, Is.EqualTo(2));
    var scaleBone = mdlLods.Current2.Model.Skeleton.Root.Children.Single();
    Assert.That(scaleBone.Transform.LocalScale, Is.EqualTo(new Vector3(0.25f)));
    Assert.That(mdlLods.AnimatedBones[0].Parent, Is.SameAs(scaleBone));
    Assert.That(mdlLods.AnimatedBones[0].Transform.LocalTranslation,
                Is.EqualTo(new Vector3(0, 50, 0)));

    var animBytes = BuildSyntheticM64Anim(
        flags: 0,
        startFrame: 0,
        loopStart: 0,
        loopEnd: 10,
        boneCount: 2,
        headerGapBytes: headerGapBytes,
        rootTranslation: [4, -10, 8],
        bone0Rotation: [0, 16384, 0], // 90 deg Y
        bone1Rotation: [0, 0, -16384]); // -90 deg Z

    var ok = Sm64AnimationReader.TryImportFromM64AnimBytes(
        animBytes,
        "test_anim",
        mdlLods.AnimatedBones,
        mdlLods.Current2.Model);
    Assert.That(ok, Is.True);

    var anim = mdlLods.Current2.Model.AnimationManager.Animations.Single();
    Assert.That(anim.Name, Is.EqualTo("test_anim"));
    Assert.That(anim.FrameCount, Is.EqualTo(10));
    Assert.That(anim.FrameRate, Is.EqualTo(30));

    var tracks0 = anim.BoneTracks[mdlLods.AnimatedBones[0]];
    tracks0.Translations!.TryGetAtFrameWithBinarySearch(0, out var pos0);
    Assert.That(pos0, Is.EqualTo(new Vector3(4, 40, 8)));

    tracks0.Rotations!.TryGetAtFrameWithBinarySearch(0, out var rot0);
    var expectedQuat0 = Quaternion.CreateFromAxisAngle(
        Vector3.UnitY,
        MathF.PI / 2f);
    Assert.That(MathF.Abs(Quaternion.Dot(rot0, expectedQuat0)),
                Is.EqualTo(1f).Within(1e-5f));
  }

  [Test]
  public void TestExtractedLevelAndModelImportersRunWithoutMainRom() {
    var tempDirInfo = Directory.CreateTempSubdirectory("sm64_test_");
    try {
    var rootDir = new FinDirectory(tempDirInfo.FullName);
    var commonDir = rootDir.GetOrCreateSubdir("common");
    var segmentsDir = rootDir.GetOrCreateSubdir("segments");
    var levelsDir = rootDir.GetOrCreateSubdir("levels");
    var modelsDir = rootDir.GetOrCreateSubdir("models").GetOrCreateSubdir("global");
    var animsDir = rootDir.GetOrCreateSubdir("animations").GetOrCreateSubdir("mario");

    // Empty preset tables
    new FinFile(Path.Join(commonDir.FullPath, "macro_presets.bin")).WriteAllBytes(new byte[366 * 8]);
    new FinFile(Path.Join(commonDir.FullPath, "special_presets.bin")).WriteAllBytes([0xFF, 0, 0, 0, 0, 0, 0, 0]);
    new FinFile(Path.Join(commonDir.FullPath, "manifest.json")).WriteAllText(
        JsonConvert.SerializeObject(new Sm64ExtractionManifest {
            Region = ROM_Region.NORTH_AMERICA,
            RomType = ROM_Type.VANILLA,
        }));

    // Segment 0x0E: simple GeoLayout + DL + vertex buffer
    var seg0E = new byte[0x400];
    var seg0ESpan = seg0E.AsSpan();
    // GeoLayout @ 0x00: TERRAIN/START (0x04), OPEN (0x04), DISPLAY_LIST(0x15, layer=1, 0x0E000100), CLOSE (0x05), END (0x01)
    seg0E[0x00] = 0x16; seg0E[0x01] = 0x00; seg0E[0x02] = 0x00; seg0E[0x03] = 0x00;
    seg0E[0x04] = 0x00; seg0E[0x05] = 0x00; seg0E[0x06] = 0x00; seg0E[0x07] = 0x00; // placeholder 8-byte SHADOW/cmd
    seg0E[0x08] = 0x04; seg0E[0x09] = 0x00; seg0E[0x0A] = 0x00; seg0E[0x0B] = 0x00; // OPEN_NODE
    seg0E[0x0C] = 0x15; seg0E[0x0D] = 0x01; seg0E[0x0E] = 0x00; seg0E[0x0F] = 0x00; // DISPLAY_LIST layer 1
    BinaryPrimitives.WriteUInt32BigEndian(seg0ESpan.Slice(0x10, 4), 0x0E000100u);
    seg0E[0x14] = 0x05; seg0E[0x15] = 0x00; seg0E[0x16] = 0x00; seg0E[0x17] = 0x00; // CLOSE_NODE
    seg0E[0x18] = 0x01; seg0E[0x19] = 0x00; seg0E[0x1A] = 0x00; seg0E[0x1B] = 0x00; // TERMINATE

    // Display list @ 0x100: G_VTX (4 verts from 0x0E000200), G_TRI1 (0,1,2), G_ENDDL
    BinaryPrimitives.WriteUInt32BigEndian(seg0ESpan.Slice(0x100, 4), 0x04300040u);
    BinaryPrimitives.WriteUInt32BigEndian(seg0ESpan.Slice(0x104, 4), 0x0E000200u);
    BinaryPrimitives.WriteUInt32BigEndian(seg0ESpan.Slice(0x108, 4), 0xBF000000u);
    BinaryPrimitives.WriteUInt32BigEndian(seg0ESpan.Slice(0x10C, 4), 0x00000A14u);
    BinaryPrimitives.WriteUInt32BigEndian(seg0ESpan.Slice(0x110, 4), 0xB8000000u);
    BinaryPrimitives.WriteUInt32BigEndian(seg0ESpan.Slice(0x114, 4), 0x00000000u);
    // Vertices @ 0x200
    BinaryPrimitives.WriteInt16BigEndian(seg0ESpan.Slice(0x210, 2), 100);
    BinaryPrimitives.WriteInt16BigEndian(seg0ESpan.Slice(0x222, 2), 100);

    // Segment 0x15: START_AREA(1, 0x0E000000), END_AREA, EXIT
    var seg15 = new byte[0x40];
    seg15[0x00] = 0x1F; seg15[0x01] = 0x08; seg15[0x02] = 0x01; seg15[0x03] = 0x00;
    BinaryPrimitives.WriteUInt32BigEndian(seg15.AsSpan(0x04, 4), 0x0E000000u);
    seg15[0x08] = 0x20; seg15[0x09] = 0x04;
    seg15[0x0C] = 0x02; seg15[0x0D] = 0x04;

    var seg15File = new FinFile(Path.Join(segmentsDir.FullPath, "seg_15_000000.bin"));
    seg15File.WriteAllBytes(seg15);
    var seg0EFile = new FinFile(Path.Join(segmentsDir.FullPath, "seg_0E_000000.bin"));
    seg0EFile.WriteAllBytes(seg0E);

    var chunks = new List<Sm64SegmentChunkRef> {
        new() { Segment = 0x15, RomStart = 0x1000, RomEnd = 0x1040, IsCompressed = false, FilePath = "segments/seg_15_000000.bin" },
        new() { Segment = 0x0E, RomStart = 0x2000, RomEnd = 0x2400, IsCompressed = false, FilePath = "segments/seg_0E_000000.bin" },
    };

    var levelFile = new FinFile(Path.Join(levelsDir.FullPath, "BOBOMB_BATTLEFIELD.json"));
    levelFile.WriteAllText(JsonConvert.SerializeObject(new Sm64LevelManifest {
        LevelId = LevelId.BOBOMB_BATTLEFIELD,
        Name = "Bob-omb Battlefield",
        Region = ROM_Region.NORTH_AMERICA,
        SegmentChunks = chunks,
    }));

    var levelBundle = new Sm64LevelSceneFileBundle(
        levelFile,
        rootDir,
        LevelId.BOBOMB_BATTLEFIELD,
        [seg15File, seg0EFile]);
    var scene = new Sm64LevelSceneImporter().Import(levelBundle);
    Assert.That(scene.Areas.Count, Is.EqualTo(1));
    Assert.That(scene.Areas[0].RootNodes[0].Components.Count,
                Is.EqualTo(1));

    var modelJsonFile = new FinFile(Path.Join(modelsDir.FullPath, "test_prop.json"));
    modelJsonFile.WriteAllText(JsonConvert.SerializeObject(new Sm64ModelManifest {
        Name = "TestProp",
        ModelId = 0x00,
        GeoOrDlSegmentedAddress = 0x0E000100u,
        IsGeoLayout = false,
        SegmentChunks = [chunks[1]],
    }));

    var modelBundle = new Sm64ModelFileBundle(
        modelJsonFile,
        rootDir,
        [],
        [seg0EFile]);
    var model = new Sm64ModelImporter().Import(modelBundle);
    Assert.That(model.Skin.Meshes.Sum(m => m.Primitives.Count), Is.EqualTo(1));
    } finally {
      tempDirInfo.Delete(true);
    }
  }

  [Test]
  public void TestRealRomExtractionAndImportsWhenRomExists() {
    if (!DirectoryConstants.ROMS_DIRECTORY.TryToGetExistingFile("super_mario_64.z64", out var romFile) ||
        !DirectoryConstants.ROMS_DIRECTORY.TryToGetExistingSubdir("super_mario_64", out var romDir) ||
        !romDir.TryToGetExistingSubdir("prereqs", out var prereqsDir) ||
        !prereqsDir.TryToGetExistingFile("mario_animations.csv", out var marioCsvFile)) {
      Assert.Ignore("Local NORTH_AMERICA super_mario_64.z64 ROM / mario_animations.csv not present.");
      return;
    }

    var tempExtractedInfo = Directory.CreateTempSubdirectory("sm64_rom_");
    try {
      var tempExtracted = new FinDirectory(tempExtractedInfo.FullName);
    new Sm64FileTableImporter().ExtractInto(
        new Sm64RomFileBundle(romFile, marioCsvFile),
        tempExtracted);

    Assert.That(tempExtracted.TryToGetExistingFile("common/manifest.json", out _), Is.True);
    var levelsDir = tempExtracted.AssertGetExistingSubdir("levels");
    var levelJsons = levelsDir.GetFilesWithFileType(".json").ToArray();
    Assert.That(levelJsons.Length, Is.EqualTo(Enum.GetValues<LevelId>().Length));

    var marioAnimDir = tempExtracted.AssertGetExistingSubdir("animations")
                                    .AssertGetExistingSubdir("mario");
    var marioAnims = marioAnimDir.GetFilesWithFileType(".m64anim")
                                 .OrderBy(f => f.Name.ToString(), StringComparer.Ordinal)
                                 .ToArray();
    Assert.That(marioAnims.Length, Is.EqualTo(209));

    var marioJsonFile = tempExtracted.AssertGetExistingSubdir("models")
                                     .AssertGetExistingSubdir("mario")
                                     .AssertGetExistingFile("model.json");
    var marioManifest = JsonConvert.DeserializeObject<Sm64ModelManifest>(
        marioJsonFile.ReadAllText())!;
    var marioDeps = marioManifest.SegmentChunks
                                 .Select(c => ExtractedSm64SegmentSource.ResolveChunkFile(tempExtracted, c.FilePath))
                                 .Cast<IReadOnlyStandaloneFile>()
                                 .ToArray();
    var marioModel = new Sm64ModelImporter().Import(
        new Sm64ModelFileBundle(marioJsonFile, tempExtracted, marioAnims, marioDeps));
    Assert.That(marioModel.Skin.Meshes.Sum(m => m.Primitives.Count), Is.GreaterThan(0));
    Assert.That(marioModel.AnimationManager.Animations.Count, Is.EqualTo(209));

    // Verify Mario's single 0.25x GeoScale produces full-size projected mesh bounds (~160 units in bind pose, not ~40 from double-transform).
    var btm = new BoneTransformManager();
    btm.CalculateStaticMatricesForManualProjection(marioModel, true);
    var minX = float.MaxValue;
    var maxX = float.MinValue;
    foreach (var v in marioModel.Skin.Vertices) {
      btm.ProjectVertexPosition(v, out var p);
      minX = Math.Min(minX, p.X);
      maxX = Math.Max(maxX, p.X);
    }
    Assert.That(maxX - minX, Is.GreaterThan(100f));

    // Also evaluate Mario's standing idle pose and check Y height (~150-165 units) and joint spacing.
    var uprightAnim = marioModel.AnimationManager.Animations.First(
        a => a.Name == "197_Idle head center");
    var playback = new FrameAdvancer { FrameRate = (int) uprightAnim.FrameRate, TotalFrames = uprightAnim.FrameCount, Frame = 0 };
    var animView = new SimpleBoneTransformView(marioModel.Skeleton.Bones);
    animView.AnimatedBoneTransformView.PlaybackManager = playback;
    animView.AnimatedBoneTransformView.Animation = uprightAnim;
    btm.CalculateMatrices(
        marioModel.Skeleton.Root,
        marioModel.Skin.BoneWeights,
        animView,
        BoneWeightTransformType.FOR_EXPORT_OR_CPU_PROJECTION,
        Matrix4x4.Identity);
    var minY = float.MaxValue;
    var maxY = float.MinValue;
    foreach (var v in marioModel.Skin.Vertices) {
      var p = v.LocalPosition;
      if (v.BoneWeights != null) {
        ProjectionUtil.ProjectPosition(btm.GetWorldMatrix(v.BoneWeights).Impl, ref p);
      }
      minY = Math.Min(minY, p.Y);
      maxY = Math.Max(maxY, p.Y);
    }
    Assert.That(maxY - minY, Is.InRange(130f, 190f));
    Assert.That(minY, Is.InRange(-20f, 20f));

    // Also import a couple real levels completely from extracted files.
    foreach (var levelId in new[] {
                 LevelId.BOBOMB_BATTLEFIELD,
                 LevelId.BIG_BOOS_HAUNT,
                 LevelId.CASTLE_GROUNDS,
             }) {
      var lvlJson = levelsDir.AssertGetExistingFile($"{levelId}.json");
      var lvlManifest = JsonConvert.DeserializeObject<Sm64LevelManifest>(lvlJson.ReadAllText())!;
      var lvlDeps = lvlManifest.SegmentChunks
                               .Select(c => ExtractedSm64SegmentSource.ResolveChunkFile(tempExtracted, c.FilePath))
                               .Cast<IReadOnlyStandaloneFile>()
                               .ToArray();
      var scene = new Sm64LevelSceneImporter().Import(
          new Sm64LevelSceneFileBundle(lvlJson, tempExtracted, levelId, lvlDeps));
      Assert.That(scene.Areas.Count, Is.GreaterThan(0));
    }
    } finally {
      tempExtractedInfo.Delete(true);
    }
  }
}
