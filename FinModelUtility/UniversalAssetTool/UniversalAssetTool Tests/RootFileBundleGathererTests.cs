using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;

using fin.io;
using fin.util.progress;

using uni.games;

using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace uni;

[NonParallelizable]
public sealed class RootFileBundleGathererTests {
  [TearDown]
  public void Setup() {
    FinFileSystem.FileSystem = new FileSystem();
  }

  private const string CONFIG_JSON_ = @"
{
  ""Exporter"": {
    ""ExportedFormats"": [
      "".fbx"",
      "".glb""
    ],
    ""ExportAllTextures"": true,
    ""ExportedModelScaleSource"": ""GAME_CONFIG""
  },
  ""Extractor"": {
    ""UseMultithreadingToExtractRoms"": true
  },
  ""Viewer"": {
    ""AutomaticallyPlayGameAudioForModel"": false,
    ""RotateLight"": false,
    ""ShowGrid"": true,
    ""ShowSkeleton"": false,
    ""ViewerModelScaleSource"": ""MIN_MAX_BOUNDS""
  },
  ""ThirdParty"": {
    ""ExportBoneScaleAnimationsSeparately"": false
  },
  ""Debug"": {
    ""VerboseConsole"": false
  }
}";

  [Test]
  public void TestEmptyFromVisualStudio() {
    {
      var mockFileSystem = new MockFileSystem();

      mockFileSystem.AddDirectory("FinModelUtility");
      mockFileSystem.AddDirectory("cli/config");
      mockFileSystem.AddDirectory("cli/out");
      mockFileSystem.AddDirectory("cli/roms");
      mockFileSystem.AddDirectory("cli/tools/dll");
      mockFileSystem.AddDirectory("cli/tools/universal_asset_tool");
      mockFileSystem.AddFile("cli/config.json",
                             new MockFileData(CONFIG_JSON_));

      mockFileSystem.Directory.SetCurrentDirectory(
          "FinModelUtility/some/game");

      FinFileSystem.FileSystem = mockFileSystem;
    }

    var percentageProgress = new PercentageProgress();
    var root = new RootFileBundleGatherer().GatherAllFiles(
        percentageProgress,
        out _);
    Assert.AreEqual(0, root.Subdirs.Count);
    Assert.AreEqual(0, root.FileBundles.Count);
  }

  [Test]
  public void TestEmptyFromBundled() {
    {
      var mockFileSystem = new MockFileSystem();

      mockFileSystem.AddDirectory("cli/config");
      mockFileSystem.AddDirectory("cli/out");
      mockFileSystem.AddDirectory("cli/roms");
      mockFileSystem.AddDirectory("cli/tools/dll");
      mockFileSystem.AddDirectory("cli/tools/universal_asset_tool");
      mockFileSystem.AddFile("cli/config.json",
                             new MockFileData(CONFIG_JSON_));

      mockFileSystem.Directory.SetCurrentDirectory(
          "cli/tools/universal_asset_tool");

      FinFileSystem.FileSystem = mockFileSystem;
    }

    var percentageProgress = new PercentageProgress();
    var root = new RootFileBundleGatherer().GatherAllFiles(
        percentageProgress,
        out _);
    Assert.AreEqual(0, root.Subdirs.Count);
    Assert.AreEqual(0, root.FileBundles.Count);
  }

  [Test]
  public void TestEmptyFromGithub() {
    {
      var mockFileSystem = new MockFileSystem();

      mockFileSystem.AddDirectory("config");
      mockFileSystem.AddDirectory("out");
      mockFileSystem.AddDirectory("roms");
      mockFileSystem.AddDirectory("tools/dll");
      mockFileSystem.AddDirectory("tools/universal_asset_tool");
      mockFileSystem.AddFile("config.json", new MockFileData(CONFIG_JSON_));

      mockFileSystem.Directory.SetCurrentDirectory(
          "tools/universal_asset_tool");

      FinFileSystem.FileSystem = mockFileSystem;
    }

    var percentageProgress = new PercentageProgress();
    var root = new RootFileBundleGatherer().GatherAllFiles(
        percentageProgress,
        out _);
    Assert.AreEqual(0, root.Subdirs.Count);
    Assert.AreEqual(0, root.FileBundles.Count);
  }

  [Test]
  public void TestHasBeenExtractedIsReadOnlyAndGcnRomIndexRefreshes() {
    var mockFileSystem = new MockFileSystem();
    mockFileSystem.AddDirectory("FinModelUtility");
    mockFileSystem.AddDirectory("cli/config");
    mockFileSystem.AddDirectory("cli/out");
    mockFileSystem.AddDirectory("cli/roms");
    mockFileSystem.AddDirectory("cli/tools/dll");
    mockFileSystem.AddDirectory("cli/tools/universal_asset_tool");
    mockFileSystem.AddFile("cli/config.json", new MockFileData(CONFIG_JSON_));
    mockFileSystem.Directory.SetCurrentDirectory("FinModelUtility/some/game");

    FinFileSystem.FileSystem = mockFileSystem;

    var romsRoot = fin.common.DirectoryConstants.ROMS_DIRECTORY.FullPath;
    mockFileSystem.AddDirectory(romsRoot);

    Assert.IsFalse(ExtractorUtil.HasBeenExtracted("missing_game"));
    Assert.IsFalse(mockFileSystem.Directory.Exists(
                       Path.Join(romsRoot, "missing_game")));

    Assert.IsTrue(
        ExtractorUtil.HasNotBeenExtractedYet("new_game", out var extractedDir));
    Assert.IsTrue(mockFileSystem.Directory.Exists(extractedDir.FullPath));
    Assert.IsFalse(ExtractorUtil.HasBeenExtracted("new_game"));

    Assert.IsFalse(uni.platforms.gcn.GcnFileHierarchyExtractor.TryToFindRom(
                       "sample_gcn",
                       new HashSet<string> { "GALE01" },
                       out _));

    var isoHeader = new byte[0x20];
    System.Text.Encoding.ASCII.GetBytes("GALE01").CopyTo(isoHeader, 0);
    isoHeader[0x1C] = 0xC2;
    isoHeader[0x1D] = 0x33;
    isoHeader[0x1E] = 0x9F;
    isoHeader[0x1F] = 0x3D;

    var romPath = Path.Join(romsRoot, "melee_copy.iso");
    mockFileSystem.AddFile(romPath, new MockFileData(isoHeader));
    mockFileSystem.Directory.SetLastWriteTimeUtc(
        romsRoot,
        DateTime.UtcNow.AddSeconds(5));

    Assert.IsTrue(uni.platforms.gcn.GcnFileHierarchyExtractor.TryToFindRom(
                      "sample_gcn",
                      new HashSet<string> { "GALE01" },
                      out var foundRom));
    Assert.AreEqual(romPath, foundRom.FullPath);
  }

  [Test]
  public void TestDiscExtractorUsesExistingExtractedWithoutReextracting() {
    var mockFileSystem = new MockFileSystem();
    mockFileSystem.AddDirectory("FinModelUtility");
    mockFileSystem.AddDirectory("cli/config");
    mockFileSystem.AddDirectory("cli/out");
    mockFileSystem.AddDirectory("cli/roms");
    mockFileSystem.AddDirectory("cli/tools/dll");
    mockFileSystem.AddDirectory("cli/tools/universal_asset_tool");
    mockFileSystem.AddFile("cli/config.json", new MockFileData(CONFIG_JSON_));
    mockFileSystem.Directory.SetCurrentDirectory("FinModelUtility/some/game");

    FinFileSystem.FileSystem = mockFileSystem;

    var extractedDir = ExtractorUtil.GetOrCreateExtractedDirectory("ps1_game");
    mockFileSystem.AddFile(
        Path.Join(extractedDir.FullPath, "DATA.BIN"),
        new MockFileData("cached"));

    Assert.IsTrue(
        uni.platforms.DiscFileHierarchyExtractor.HasRomOrExtractedDirectory(
            "ps1_game"));
    Assert.IsTrue(
        uni.platforms.DiscFileHierarchyExtractor.TryToExtractFromGame(
            "ps1_game",
            out var hierarchyWithoutIso));
    Assert.IsNotNull(hierarchyWithoutIso);
    Assert.AreEqual(1, hierarchyWithoutIso.Root.GetExistingFiles().Count());

    // Even with an invalid dummy .iso present, existing extracted files prevent re-extraction.
    var romPath = Path.Join(
        fin.common.DirectoryConstants.ROMS_DIRECTORY.FullPath,
        "ps1_game.iso");
    mockFileSystem.AddFile(romPath, new MockFileData([0x00, 0x01]));
    Assert.IsTrue(
        uni.platforms.DiscFileHierarchyExtractor.TryToExtractFromGame(
            "ps1_game",
            out var hierarchyWithIso));
    Assert.AreEqual(1, hierarchyWithIso.Root.GetExistingFiles().Count());
  }
}