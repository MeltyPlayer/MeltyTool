using System.Text;

using fin.image;
using fin.io;
using fin.model;
using fin.testing;

using NUnit.Framework;

using vrml.api;

using Assert = NUnit.Framework.Assert;

namespace vrml;

public sealed class VrmlFlipbookTests {
  [Test]
  public void TestHmDoorFlipbookRespectsTimeSensorCycleInterval() {
    FinImage.Initialize();

    var goldensDir = GoldenAssert.GetRootGoldensDirectory(
        typeof(VrmlFlipbookTests).Assembly);
    var wrlFile = goldensDir
                  .AssertGetExistingSubdir("Hm/input")
                  .AssertGetExistingFile("Hm.wrl");

    var model = new VrmlModelImporter().Import(
        new VrmlModelFileBundle { WrlFile = new FinFile(wrlFile.FullPath) });

    Assert.That(model.AnimationManager.Animations.Count, Is.EqualTo(1));
    var anim = model.AnimationManager.Animations[0];
    Assert.That(anim.Name, Is.EqualTo("Door"));
    Assert.That(anim.FrameRate, Is.EqualTo(30f));
    Assert.That(anim.FrameCount, Is.EqualTo(30));

    var track = anim.TextureTracks.Single();
    var swaps = track.FlipbookSwaps!;
    Assert.That(swaps.AnimationLength, Is.EqualTo(30));

    var keyframeNames = swaps.Definitions
                             .Select(k => (k.Frame, k.ValueOut?.Name))
                             .ToArray();
    Assert.That(keyframeNames,
                Is.EqualTo(new[] {
                    (0f, "door00"),
                    (7.5f, "door01"),
                    (15f, "door02"),
                    (22.5f, "door03"),
                }));

    swaps.TryGetAtFrameWithBinarySearch(0f, out var f0);
    swaps.TryGetAtFrameWithBinarySearch(8f, out var f1);
    swaps.TryGetAtFrameWithBinarySearch(16f, out var f2);
    swaps.TryGetAtFrameWithBinarySearch(24f, out var f3);
    Assert.That(new[] { f0?.Name, f1?.Name, f2?.Name, f3?.Name },
                Is.EqualTo(new[] { "door00", "door01", "door02", "door03" }));
  }

  [Test]
  public void TestIsbPicturePlayOrderFrameCountAndExplicitTimerInterval() {
    FinImage.Initialize();

    var goldensDir = GoldenAssert.GetRootGoldensDirectory(
        typeof(VrmlFlipbookTests).Assembly);
    var hmWrl = goldensDir
                .AssertGetExistingSubdir("Hm/input")
                .AssertGetExistingFile("Hm.wrl");

    var backwardModel = ImportWithHmAssets_(
        hmWrl.FullPath,
        """
        #VRML V2.0 utf8
        DEF Timer TimeSensor {
          cycleInterval 2
          loop TRUE
        }
        DEF Pic ISBPicture {
          frameCount 3
          playOrder 1
          frames [
            ImageTexture { url "Door00.gif" }
            ImageTexture { url "Door01.gif" }
            ImageTexture { url "Door02.gif" }
            ImageTexture { url "Door03.gif" }
          ]
        }
        ROUTE Timer.fraction_changed TO Pic.switchTime
        """);

    var backwardAnim = backwardModel.AnimationManager.Animations.Single();
    Assert.That(backwardAnim.FrameCount, Is.EqualTo(60));
    Assert.That(
        backwardAnim.TextureTracks.Single().FlipbookSwaps!.Definitions
                    .Select(k => k.ValueOut?.Name)
                    .ToArray(),
        Is.EqualTo(new[] { "door02", "door01", "door00" }));

    var pingPongModel = ImportWithHmAssets_(
        hmWrl.FullPath,
        """
        #VRML V2.0 utf8
        DEF Pic ISBPicture {
          playOrder 2
          frames [
            ImageTexture { url "Door00.gif" }
            ImageTexture { url "Door01.gif" }
            ImageTexture { url "Door02.gif" }
          ]
        }
        """);

    var pingPongAnim = pingPongModel.AnimationManager.Animations.Single();
    Assert.That(pingPongAnim.FrameCount, Is.EqualTo(30));
    Assert.That(
        pingPongAnim.TextureTracks.Single().FlipbookSwaps!.Definitions
                    .Select(k => k.ValueOut?.Name)
                    .ToArray(),
        Is.EqualTo(new[] { "door00", "door01", "door02", "door01" }));
  }

  private static IModel ImportWithHmAssets_(
      string hmWrlPath,
      string wrlText) {
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(wrlText));
    var (vrmlScene, definitions) = VrmlParser.Parse(stream);
    return VrmlModelImporter.Import(
        vrmlScene,
        definitions,
        new VrmlModelFileBundle { WrlFile = new FinFile(hmWrlPath) },
        []);
  }
}

