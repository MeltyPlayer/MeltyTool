using System.Drawing;
using System.Numerics;

using fin.data.lazy;
using fin.image;
using fin.io;
using fin.math.floats;
using fin.math.rotations;
using fin.model;
using fin.model.impl;
using fin.model.io;
using fin.model.io.importers;
using fin.model.util;
using fin.util.enumerables;
using fin.util.sets;

using schema.binary;

namespace facade.api;

public sealed record FacadeRoomModelFileBundle(
    IReadOnlyTreeFile MainFile,
    IReadOnlyTreeDirectory PrereqsDirectory)
    : IModelFileBundle<FacadeRoomModelFileBundle, FacadeRoomModelImporter>;

/// <summary>
///   The models are unfortunately hardcoded in the game's logic. They're
///   defined within the function starting at 0x100925a0 in animEngineDLL.dll.
///   These calls have been replicated here.
/// </summary>
public sealed class FacadeRoomModelImporter
    : IModelImporter<FacadeRoomModelImporter, FacadeRoomModelFileBundle> {
  public IModel Import(FacadeRoomModelFileBundle fileBundle)
    => new FacadeRoomModelBuilder(fileBundle).Model;
}

public enum FilmstripId {
  PLANT = 0x0,
  ASHTRAY = 0x1,
  MARTINI_GLASS = 0x2,
  RED_WINE_BOTTLE = 0x3,
  WHITE_WINE_BOTTLE = 0x4,
  CLASSIC_MARTINI = 0x5,
  PLAYERS_DRINK = 0x6,
  PAINTING_1 = 0x10,
  LITTLE_PAINTING = 0x11,
  WEDDING_PHOTO = 0x12,
  TUSCANY = 0x13,
  GOWN_SKETCH_1 = 0x14,
  POST_ITS = 0x15,
  GOWN_SKETCH_4 = 0x16,
  PHONE = 0x17,
  ANSWERING_MACHINE = 0x18,
  EIGHT_BALL = 0x19,
  BRASS_BULL = 0x1A,
  TRINKET_1 = 0x1B,
  TRINKET_2 = 0x1C,
  TRINKET_3 = 0x1D,
  TRINKET_4 = 0x1E,
  TRINKET_5 = 0x1F,
  TRINKET_6 = 0x20,
  TRINKET_7 = 0x21,
  TRINKET_8 = 0x22,
  RUG = 0x23,
  FRONT_DOOR = 0x24,
  BEDROOM_DOOR = 0x25,
  ELEVATOR = 0x26,
  ELEVATOR_BUTTON = 0x27,
  EIGHT_BALL_MESSAGE = 0x2A,
  BLACK_STRIPES = 0x2B,
  WHITE_CABINET_DOOR = 0x2C,
  WHITE_CABINET_DOOR_2 = 0x2D,
  NYC = 0x2E,
}

public enum ColorId {
  WHITE = 0x6,
  FRIDGE_BOTTOM = 0x10,
  WINDOW = 0x20,
  FRIDGE = 0x24,
  COLOR_0x2E = 0x2E,
  COLOR_0x2F = 0x2F,
  COLOR_0x30 = 0x30,
  COLOR_0x31 = 0x31,
  COLOR_0x32 = 0x32,
  COLOR_0x33 = 0x33,
  LIVING_ROOM_FRONT_WALL = 0x34,
  FOYER_WALL = 0x35,
  COLOR_0x36 = 0x36,
  COLOR_0x37 = 0x37,
  CEILING = 0x38,
  COLOR_0x39 = 0x39,
  COLOR_0x3A = 0x3A,
  FLOOR = 0x3b,
  LIVING_ROOM_WALL = 0xFF,
}

file class FacadeRoomModelBuilder {
  private readonly FacadeRoomModelFileBundle fileBundle_;

  private readonly
      LazyDictionary<(
          FilmstripId? filmstripId,
          ColorId? colorId,
          bool removeBackground),
          IReadOnlyMaterial> lazyMaterials_;

  public ModelImpl Model { get; }

  public FacadeRoomModelBuilder(FacadeRoomModelFileBundle fileBundle) {
    this.fileBundle_ = fileBundle;

    var files = fileBundle.MainFile.AsFileSet();
    this.Model = new ModelImpl {
        FileBundle = fileBundle,
        Files = files,
    };

    this.lazyMaterials_
        = new LazyDictionary<(FilmstripId? filmstripId, ColorId? colorId, bool
            removeBackground),
            IReadOnlyMaterial>(tuple => {
          var (filmstripId, colorId, removeBackground) = tuple;

          var textureFileName = filmstripId switch {
              FilmstripId.PLANT                => "plant.bmp",
              FilmstripId.ASHTRAY              => "ashtray.bmp",
              FilmstripId.MARTINI_GLASS        => "martini_empty_hold.bmp",
              FilmstripId.RED_WINE_BOTTLE      => "redwinebottle.bmp",
              FilmstripId.WHITE_WINE_BOTTLE    => "whitewinebottle.bmp",
              FilmstripId.CLASSIC_MARTINI      => "martini_classic_hold1.bmp",
              FilmstripId.PLAYERS_DRINK        => "martini_cosmo_hold1.bmp",
              FilmstripId.PAINTING_1           => "painting1.bmp",
              FilmstripId.LITTLE_PAINTING      => "littlepainting.bmp",
              FilmstripId.WEDDING_PHOTO        => "weddingpic.bmp",
              FilmstripId.TUSCANY              => "tuscany.bmp",
              FilmstripId.GOWN_SKETCH_1        => "gownsketch1.bmp",
              FilmstripId.POST_ITS             => "post_its.bmp",
              FilmstripId.GOWN_SKETCH_4        => "gownsketch4.bmp",
              FilmstripId.PHONE                => "phoneontable.bmp",
              FilmstripId.ANSWERING_MACHINE    => "answeringmachine.bmp",
              FilmstripId.EIGHT_BALL           => "eightball.bmp",
              FilmstripId.BRASS_BULL           => "brassbull.bmp",
              FilmstripId.TRINKET_1            => "trinket1.bmp",
              FilmstripId.TRINKET_2            => "trinket2.bmp",
              FilmstripId.TRINKET_3            => "trinket3.bmp",
              FilmstripId.TRINKET_4            => "trinket4.bmp",
              FilmstripId.TRINKET_5            => "trinket5.bmp",
              FilmstripId.TRINKET_6            => "trinket6.bmp",
              FilmstripId.TRINKET_7            => "trinket7.bmp",
              FilmstripId.TRINKET_8            => "trinket8.bmp",
              FilmstripId.RUG                  => "rug.bmp",
              FilmstripId.FRONT_DOOR           => "frontdoor.bmp",
              FilmstripId.BEDROOM_DOOR         => "bedroomdoor.bmp",
              FilmstripId.ELEVATOR             => "elevator.bmp",
              FilmstripId.ELEVATOR_BUTTON      => "elevatorButton.bmp",
              FilmstripId.EIGHT_BALL_MESSAGE   => "eightballMessages.bmp",
              FilmstripId.BLACK_STRIPES        => "blackstripes.bmp",
              FilmstripId.WHITE_CABINET_DOOR   => "whitecabinetdoor.bmp",
              FilmstripId.WHITE_CABINET_DOOR_2 => "whitecabinetdoor2.bmp",
              FilmstripId.NYC                  => "nyc.bmp",
              _                                => null,
          };

          // From function at 0x100910f0
          Color? color = colorId switch {
              (ColorId) 0x0 => Color.FromArgb((byte) (255 * .96f),
                                              (byte) (255 * .87f),
                                              (byte) (255 * .81f)),
              (ColorId) 0x1 => Color.FromArgb((byte) (255 * .628f),
                                              (byte) (255 * .734f),
                                              (byte) (255 * .921f)),
              (ColorId) 0x2 => Color.FromArgb((byte) (255 * .52f),
                                              (byte) (255 * .515f),
                                              (byte) (255 * .52f)),
              (ColorId) 0x3 => Color.FromArgb((byte) (255 * .2f),
                                              (byte) (255 * .2f),
                                              (byte) (255 * .3f)),
              (ColorId) 0x4 => Color.FromArgb((byte) (255 * .42f),
                                              (byte) (255 * .415f),
                                              (byte) (255 * .42f)),
              (ColorId) 0x5 => Color.FromArgb((byte) (255 * .428f),
                                              (byte) (255 * .534f),
                                              (byte) (255 * .721f)),
              (ColorId) 0x6 => Color.White,
              (ColorId) 0x7 => Color.FromArgb((byte) (255 * .25f),
                                              (byte) (255 * .15f),
                                              (byte) (255 * .1f)),
              (ColorId) 0x8 => Color.FromArgb((byte) (255 * 1f),
                                              (byte) (255 * .75f),
                                              (byte) (255 * .7f)),
              (ColorId) 0x9 => Color.FromArgb((byte) (255 * 1f),
                                              (byte) (255 * .8f),
                                              (byte) (255 * 0f)),
              (ColorId) 0xA => Color.FromArgb((byte) (255 * 1f),
                                              (byte) (255 * .6f),
                                              (byte) (255 * 0f)),
              (ColorId) 0xB => Color.FromArgb((byte) (255 * 1f),
                                              (byte) (255 * 1f),
                                              (byte) (255 * .95f)),
              (ColorId) 0xC => Color.FromArgb((byte) (255 * .83f),
                                              (byte) (255 * .83f),
                                              (byte) (255 * .83f)),
              (ColorId) 0xD => Color.FromArgb((byte) (255 * .75f),
                                              (byte) (255 * 1f),
                                              (byte) (255 * .75f)),
              (ColorId) 0xE => Color.FromArgb((byte) (255 * .9f),
                                              (byte) (255 * 1f),
                                              (byte) (255 * 1f)),
              (ColorId) 0xF => Color.FromArgb((byte) (255 * 1f),
                                              (byte) (255 * 1f),
                                              (byte) (255 * .9f)),
              (ColorId) 0x10 => Color.FromArgb((byte) (255 * .9f),
                                               (byte) (255 * .9f),
                                               (byte) (255 * .9f)),
              (ColorId) 0x11 => Color.FromArgb((byte) (255 * 1f),
                                               (byte) (255 * 1f),
                                               (byte) (255 * .2f)),
              (ColorId) 0x12 => Color.FromArgb((byte) (255 * .6f),
                                               (byte) (255 * .6f),
                                               (byte) (255 * .6f)),
              (ColorId) 0x13 => Color.FromArgb((byte) (255 * .5f),
                                               (byte) (255 * .5f),
                                               (byte) (255 * .5f)),
              (ColorId) 0x14 => Color.FromArgb((byte) (255 * .6f),
                                               (byte) (255 * .7f),
                                               (byte) (255 * 1f)),
              (ColorId) 0x15 => Color.FromArgb((byte) (255 * .62f),
                                               (byte) (255 * .53f),
                                               (byte) (255 * .57f)),
              (ColorId) 0x16 => Color.FromArgb((byte) (255 * .42f),
                                               (byte) (255 * .33f),
                                               (byte) (255 * .37f)),
              (ColorId) 0x17 => Color.FromArgb((byte) (255 * .273f),
                                               (byte) (255 * .222f),
                                               (byte) (255 * .191f)),
              (ColorId) 0x18 => Color.FromArgb((byte) (255 * .83f),
                                               (byte) (255 * .77f),
                                               (byte) (255 * .7f)),
              (ColorId) 0x19 => Color.FromArgb((byte) (255 * .4f),
                                               (byte) (255 * .45f),
                                               (byte) (255 * .4f)),
              (ColorId) 0x1A => Color.FromArgb((byte) (255 * .35f),
                                               (byte) (255 * .4f),
                                               (byte) (255 * .35f)),
              (ColorId) 0x1B => Color.FromArgb((byte) (255 * .6f),
                                               (byte) (255 * .5f),
                                               (byte) (255 * .3f)),
              (ColorId) 0x1C => Color.FromArgb((byte) (255 * .5f),
                                               (byte) (255 * .4f),
                                               (byte) (255 * .25f)),
              (ColorId) 0x1D => Color.FromArgb((byte) (255 * .95f),
                                               (byte) (255 * .8f),
                                               (byte) (255 * .75f)),
              (ColorId) 0x1E => Color.FromArgb((byte) (255 * .5f),
                                               (byte) (255 * .9f),
                                               (byte) (255 * .55f)),
              (ColorId) 0x1F => Color.FromArgb((byte) (255 * .77f),
                                               (byte) (255 * .73f),
                                               (byte) (255 * .7f)),
              ColorId.WINDOW => Color.FromArgb((byte) (255 * .2f),
                                               (byte) (255 * .2f),
                                               (byte) (255 * .2f),
                                               (byte) (255 * .4f)),
              (ColorId) 0x21 => Color.FromArgb((byte) (255 * 1f),
                                               (byte) (255 * 1f),
                                               (byte) (255 * .8f)),
              (ColorId) 0x22 => Color.FromArgb((byte) (255 * .95f),
                                               (byte) (255 * .85f),
                                               (byte) (255 * .78f)),
              (ColorId) 0x23 => Color.FromArgb((byte) (255 * .3f),
                                               (byte) (255 * .2f),
                                               (byte) (255 * .2f),
                                               (byte) (255 * .2f)),
              (ColorId) 0x24 => Color.FromArgb((byte) (255 * .9f),
                                               (byte) (255 * .9f),
                                               (byte) (255 * .95f)),
              (ColorId) 0x25 => Color.Transparent,
              (ColorId) 0x26 => Color.FromArgb((byte) (255 * 1f),
                                               (byte) (255 * 0f),
                                               (byte) (255 * 0f)),
              (ColorId) 0x27 => Color.FromArgb((byte) (255 * 0f),
                                               (byte) (255 * 0f),
                                               (byte) (255 * 1f)),
              (ColorId) 0x28 => Color.FromArgb((byte) (255 * 0f),
                                               (byte) (255 * 1f),
                                               (byte) (255 * 0f)),
              (ColorId) 0x29 => Color.FromArgb((byte) (255 * 1f),
                                               (byte) (255 * 0f),
                                               (byte) (255 * 1f)),
              (ColorId) 0x2A => Color.FromArgb((byte) (255 * .6f),
                                               (byte) (255 * .8f),
                                               (byte) (255 * 1f)),
              (ColorId) 0x2B => Color.FromArgb((byte) (255 * .33f),
                                               (byte) (255 * .16f),
                                               (byte) (255 * .02f)),
              (ColorId) 0x2C => Color.FromArgb((byte) (255 * .43f),
                                               (byte) (255 * .26f),
                                               (byte) (255 * .12f)),
              (ColorId) 0x2D => Color.FromArgb((byte) (255 * .53f),
                                               (byte) (255 * .36f),
                                               (byte) (255 * .22f)),
              ColorId.COLOR_0x2E => Color.FromArgb(
                  (byte) (255 * .63f),
                  (byte) (255 * .46f),
                  (byte) (255 * .32f)),
              ColorId.COLOR_0x2F => Color.FromArgb((byte) (255 * .23f),
                                                   (byte) (255 * .16f),
                                                   (byte) (255 * .02f)),
              ColorId.COLOR_0x30 => Color.FromArgb((byte) (255 * .33f),
                                                   (byte) (255 * .26f),
                                                   (byte) (255 * .12f)),
              ColorId.COLOR_0x31 => Color.FromArgb((byte) (255 * .43f),
                                                   (byte) (255 * .36f),
                                                   (byte) (255 * .22f)),
              ColorId.COLOR_0x32 => Color.FromArgb((byte) (255 * .48f),
                                                   (byte) (255 * .41f),
                                                   (byte) (255 * .27f)),

              // Dark grays
              ColorId.COLOR_0x33 => Color.FromArgb((byte) (255 * .05f),
                                                   (byte) (255 * .05f),
                                                   (byte) (255 * .05f)),
              ColorId.LIVING_ROOM_FRONT_WALL => Color.FromArgb((byte) (255 * .1f),
                                                   (byte) (255 * .1f),
                                                   (byte) (255 * .1f)),
              ColorId.FOYER_WALL => Color.FromArgb((byte) (255 * .15f),
                                                   (byte) (255 * .15f),
                                                   (byte) (255 * .15f)),
              ColorId.COLOR_0x36 => Color.FromArgb((byte) (255 * .2f),
                                                   (byte) (255 * .2f),
                                                   (byte) (255 * .2f)),
              ColorId.COLOR_0x37 => Color.FromArgb((byte) (255 * .25f),
                                                   (byte) (255 * .25f),
                                                   (byte) (255 * .25f)),
              ColorId.CEILING => Color.FromArgb((byte) (255 * .3f),
                                                   (byte) (255 * .3f),
                                                   (byte) (255 * .3f)),
              ColorId.COLOR_0x39 => Color.FromArgb((byte) (255 * .35f),
                                                   (byte) (255 * .35f),
                                                   (byte) (255 * .35f)),
              ColorId.COLOR_0x3A => Color.FromArgb((byte) (255 * .4f),
                                                   (byte) (255 * .4f),
                                                   (byte) (255 * .4f)),
              ColorId.FLOOR => Color.FromArgb((byte) (255 * .45f),
                                              (byte) (255 * .45f),
                                              (byte) (255 * .45f)),
              ColorId.LIVING_ROOM_WALL => Color.Black,
              _            => null,
          };

          if (textureFileName == null ||
              !fileBundle.PrereqsDirectory.TryToGetExistingFile(
                  textureFileName,
                  out var textureFile)) {
            var colorMaterial
                = this.Model.MaterialManager.AddColorMaterial(
                    color ?? Color.Magenta);
            colorMaterial.CullingMode = CullingMode.SHOW_BOTH;
            return colorMaterial;
          } else {
            files.Add(textureFile);

            var image = FinImage.FromFile(textureFile);
            if (removeBackground) {
              var originalImage = image;
              image = image.RemoveBackgroundColor(Color.White);
              originalImage.Dispose();
            }

            var (textureMaterial, _)
                = this.Model.MaterialManager.AddSimpleTextureMaterialFromImage(
                    image,
                    textureFile.NameWithoutExtension.ToString());
            textureMaterial.CullingMode = CullingMode.SHOW_BOTH;

            if (color != null) {
              textureMaterial.DiffuseColor = color;
            }

            return textureMaterial;
          }
        });

    this.AddScenery_();
    this.AddRoom_();
    this.AddSprites_();
  }

  private static ColorId? FromRawColorId_(int rawColorId)
    => rawColorId switch {
        < 0 or 0x26 => null,
        0           => ColorId.LIVING_ROOM_WALL,
        _           => (ColorId) (rawColorId - 1),
    };

  private void AddScenery_() {
    this.AddSceneryObject_(
        "couch",
        new Vector3(150, 0, -350),
        0x1ac5fc,
        0x1ad100,
        0x1aeeb4,
        []);
    this.AddSceneryObject_(
        "cabinet",
        new Vector3(-177, 0, -350),
        0x1b4c24,
        0x1b5728,
        0x1b70dc,
        [
            (0, 1, 2, 3),
            (0xe, 0xf, 0x10, 0x11),
            (0x12, 0x13, 0x14, 0x15),
            (6, 7, 8, 9),
            (0x1e, 0x1f, 0x20, 0x21),
            (0x22, 0x23, 0x24, 0x25),
            (0x26, 0x27, 0x28, 0x29),
            (0x2a, 0x2b, 0x2c, 0x2d),
        ]);
    this.AddSceneryObject_(
        "side table",
        new Vector3(170, 0, -210),
        0x1af6b4,
        0x1b01b8,
        0x1b1b6c,
        [
            (0x21, 0x24, 0x26, 0x22),
        ]);
    this.AddSceneryObject_(
        "work table",
        new Vector3(160, 0, -30),
        0x1b1f6c,
        0x1b2a70,
        0x1b4424,
        []);
    this.AddSceneryObject_(
        "bar",
        new Vector3(-160, 0, -120),
        0x1bcfdc,
        0x1bdae0,
        0x1bf494,
        [
            (4, 10, 9, 6),
            (2, 4, 10, 0xb),
            (1, 2, 0xb, 0xc),
        ]);
    this.AddSceneryObject_(
        "side table 2",
        new Vector3(-180, 0, -60),
        0x1af6b4,
        0x1b01b8,
        0x1b1b6c,
        []);
  }

  private void AddSceneryObject_(
      string name,
      Vector3 objectPosition,
      uint vertexOffset,
      uint vertexColorOffset,
      uint faceOffset,
      IEnumerable<(int, int, int, int)> collisionQuadIndices) {
    var animEngineDll = this.fileBundle_.PrereqsDirectory.AssertGetExistingFile(
        "animEngineDLL.dll");
    using var br = animEngineDll.OpenReadAsBinary();

    var bone = this.Model.Skeleton.Root.AddChild(objectPosition);
    bone.Name = name;

    var skin = this.Model.Skin;
    var boneWeights
        = skin.GetOrCreateBoneWeights(VertexSpace.RELATIVE_TO_BONE, bone);

    br.Position = vertexOffset;

    var positions = new List<Vector3>();
    while (!br.ReadSingle().IsRoughly(666)) {
      br.Position -= sizeof(float);
      positions.Add(br.ReadVector3());
    }

    var vertexColorIds = new int[positions.Count];
    for (var i = 0; i < vertexColorIds.Length; i++) {
      br.Position = vertexColorOffset + i * 28 + 4;
      vertexColorIds[i] = (int) br.ReadSingle();
    }

    var vertices
        = new LazyDictionary<(int index, int corner), IReadOnlyVertex>(tuple
            => {
            var (index, corner) = tuple;

            var vertex = skin.AddVertex(positions[index]);
            vertex.SetBoneWeights(boneWeights);
            vertex.SetUv(corner switch {
                0 => new Vector2(0, 1),
                1 => new Vector2(1, 1),
                2 => new Vector2(1, 0),
                3 => new Vector2(0, 0),
                _ => throw new ArgumentOutOfRangeException(),
            });

            return vertex;
          });

    br.Position = faceOffset;
    var allFaceInts = new List<int>();
    while (br.ReadInt32() != 666) {
      br.Position -= sizeof(int);
      allFaceInts.AddRange(br.ReadInt32s(15));
    }

    // (The collision is just the subset of vertices from collisionQuadIndices.)

    var mesh = skin.AddMesh();
    mesh.Name = name;

    allFaceInts.ForEachNlet(
        15,
        faceInts => {
          var vIdx0 = faceInts[0];
          if (vIdx0 == 666) {
            return false;
          }

          var vIdx1 = faceInts[1];
          var vIdx2 = faceInts[2];
          var vIdx3 = faceInts[3];

          var v0 = vertices[(vIdx0, 0)];
          var v1 = vertices[(vIdx1, 1)];
          var v2 = vertices[(vIdx2, 2)];
          var v3 = vertices[(vIdx3, 3)];

          var rawFaceColorId
              = faceInts[5] == -1 ? vertexColorIds[vIdx0] : faceInts[5];
          var faceColorId = FromRawColorId_(rawFaceColorId);
          var faceFilmstripId = (FilmstripId) faceInts[14];
          var faceMaterial
              = this.lazyMaterials_[(faceFilmstripId, faceColorId, false)];

          // Skip eColor_clear (0x26) or degenerate line-only quads.
          if (rawFaceColorId != 0x26 && (vIdx0 != vIdx3 || vIdx1 != vIdx2)) {
            var quad = mesh.AddQuads((v0, v1, v2, v3));
            quad.SetMaterial(faceMaterial);
            quad.SetInversePriority(1);
          }

          uint linePriority = 0;
          var edgeVertices = (v0, v1, v2, v3);
          ReadOnlySpan<(IReadOnlyVertex, IReadOnlyVertex)> edges = [
              (edgeVertices.v0, edgeVertices.v1),
              (edgeVertices.v1, edgeVertices.v2),
              (edgeVertices.v2, edgeVertices.v3),
              (edgeVertices.v3, edgeVertices.v0),
          ];

          for (var e = 0; e < 4; e++) {
            var rawEdgeColorId = faceInts[6 + e];
            var edgeWidth = faceInts[10 + e] * 0.125f + 0.5f;
            if (rawEdgeColorId < 0 || rawEdgeColorId == 0x26 || edgeWidth <= 0) {
              continue;
            }

            var line = mesh.AddLines(edges[e]);
            line.SetMaterial(
                this.lazyMaterials_[(null, FromRawColorId_(rawEdgeColorId), false)]);
            line.SetInversePriority(linePriority);
          }

          return true;
        });
  }

  private void AddRoom_() {
    this.AddPlane_(
        "LR_backwall1",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(70, 160),
        new Vector3(-165, 80, -500),
        0);
    this.AddPlane_(
        "LR_backwallsliver1",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(6.5f, 160),
        new Vector3(-66, 80, -500),
        0);
    this.AddPlane_(
        "LR_backwallsliver2",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(6.5f, 160),
        new Vector3(6, 80, -500),
        0);
    this.AddPlane_(
        "LR_backwall3",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(30, 160),
        new Vector3(85, 80, -500),
        0);
    this.AddPlane_(
        "LR_backwall4",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(100, 160),
        new Vector3(150, 80, -500),
        0);
    this.AddPlane_(
        "LR_backwalltoppanel",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(200, 10),
        new Vector3(-30, 155, -500),
        0);

    this.AddPlane_(
        "LR_leftwall0",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(70, 160),
        new Vector3(-200, 80, -5),
        90);
    this.AddPlane_(
        "LR_leftwall1",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(100, 160),
        new Vector3(-200, 80, -90),
        90);
    this.AddPlane_(
        "LR_leftwall2",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(100, 160),
        new Vector3(-200, 80, -190),
        90);
    this.AddPlane_(
        "LR_leftwall3",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(100, 160),
        new Vector3(-200, 80, -290),
        90);
    this.AddPlane_(
        "LR_leftwall4",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(60, 160),
        new Vector3(-200, 80, -370),
        90);
    this.AddPlane_(
        "LR_leftwall5",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(100, 160),
        new Vector3(-200, 80, -450),
        90);

    this.AddPlane_(
        "LR_rightwall0",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(100, 160),
        new Vector3(200, 80, 50),
        90);
    this.AddPlane_(
        "LR_rightwall1",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(100, 160),
        new Vector3(200, 80, -50),
        90);
    this.AddPlane_(
        "LR_rightwall2",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(100, 160),
        new Vector3(200, 80, -150),
        90);
    this.AddPlane_(
        "LR_rightwall3",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(100, 160),
        new Vector3(200, 80, -250),
        90);
    this.AddPlane_(
        "LR_rightwall4",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(100, 160),
        new Vector3(200, 80, -350),
        90);
    this.AddPlane_(
        "LR_rightwall5",
        null,
        ColorId.LIVING_ROOM_WALL,
        new Vector2(100, 160),
        new Vector3(200, 80, -450),
        90);

    this.AddPlane_(
        "LR_backwindow1",
        null,
        ColorId.WINDOW,
        new Vector2(66, 150),
        new Vector3(-101, 77, -498),
        0);
    this.AddPlane_(
        "LR_backwindow2",
        null,
        ColorId.WINDOW,
        new Vector2(66, 150),
        new Vector3(-30, 77, -498),
        0);
    this.AddPlane_(
        "LR_backwindow3",
        null,
        ColorId.WINDOW,
        new Vector2(66, 150),
        new Vector3(41, 77, -498),
        0);

    this.AddPlane_(
        "LR_frontwallL",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(60, 160),
        new Vector3(170, 80, 98),
        0);
    this.AddPlane_(
        "LR_frontwallR1",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(66, 160),
        new Vector3(17, 80, 98),
        0);
    this.AddPlane_(
        "LR_frontwallR1_real",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(50, 160),
        new Vector3(2, 80, 108),
        0);
    this.AddPlane_(
        "LR_frontwallR2",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(80, 160),
        new Vector3(-46, 80, 98),
        0);

    this.AddPlane_(
        "FY_leftwall1",
        null,
        ColorId.FOYER_WALL,
        new Vector2(100, 160),
        new Vector3(-225, 80, 72),
        60);
    this.AddPlane_(
        "FY_rightwall1",
        null,
        ColorId.FOYER_WALL,
        new Vector2(100, 160),
        new Vector3(-110, 80, 140),
        60);

    this.AddPlane_(
        "front door",
        FilmstripId.FRONT_DOOR,
        null,
        new Vector2(60, 130),
        new Vector3(-190, 65, 130),
        30);
    this.AddPlane_(
        "FD_abovefrontdoor",
        null,
        ColorId.COLOR_0x36,
        new Vector2(60, 30),
        new Vector3(-195, 145, 145),
        -30);
    this.AddPlane_(
        "FD_leftpanel",
        null,
        ColorId.COLOR_0x36,
        new Vector2(40, 160),
        new Vector3(-235, 80, 122),
        -30);
    this.AddPlane_(
        "FD_rightpanel",
        null,
        ColorId.COLOR_0x36,
        new Vector2(44, 160),
        new Vector3(-150, 80, 171),
        -30);
    this.AddPlane_(
        "FD_leftwall1",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(124, 160),
        new Vector3(-311, 80, 115),
        0);
    this.AddPlane_(
        "FD_leftwall2",
        null,
        ColorId.COLOR_0x33,
        new Vector2(100, 160),
        new Vector3(-370, 80, 150),
        90);
    this.AddPlane_(
        "FD_leftwall3",
        null,
        ColorId.COLOR_0x33,
        new Vector2(100, 160),
        new Vector3(-370, 80, 250),
        90);
    this.AddPlane_(
        "FD_leftwall4",
        null,
        ColorId.COLOR_0x33,
        new Vector2(100, 160),
        new Vector3(-370, 80, 350),
        90);
    this.AddPlane_(
        "FD_leftwall5",
        null,
        ColorId.COLOR_0x33,
        new Vector2(100, 160),
        new Vector3(-370, 80, 450),
        90);
    this.AddPlane_(
        "FD_rightwall1",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(100, 160),
        new Vector3(-135, 80, 232),
        90);
    this.AddPlane_(
        "FD_rightwall2",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(100, 160),
        new Vector3(-135, 80, 332),
        90);
    this.AddPlane_(
        "FD_rightwall3",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(100, 160),
        new Vector3(-135, 80, 432),
        90);
    this.AddPlane_(
        "FD_rightwall4",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(100, 160),
        new Vector3(-135, 80, 532),
        90);
    this.AddPlane_(
        "FD_backwall1",
        null,
        ColorId.FOYER_WALL,
        new Vector2(80, 160),
        new Vector3(-340, 80, 480),
        0);
    this.AddPlane_(
        "FD_backwall2",
        null,
        ColorId.FOYER_WALL,
        new Vector2(60, 160),
        new Vector3(-165, 80, 480),
        0);
    this.AddPlane_(
        "FD_backwall_top",
        null,
        ColorId.FOYER_WALL,
        new Vector2(110, 30),
        new Vector3(-245, 145, 480),
        0);
    this.AddPlane_(
        "FD_elevator1",
        FilmstripId.ELEVATOR,
        null,
        new Vector2(55, 130),
        new Vector3(-221, 65, 480.5f),
        0);
    this.AddPlane_(
        "FD_elevator2",
        FilmstripId.ELEVATOR,
        null,
        new Vector2(55, 130),
        new Vector3(-274, 65, 480.5f),
        0);
    this.AddPlane_(
        "elevator button",
        FilmstripId.ELEVATOR_BUTTON,
        null,
        new Vector2(7, 15),
        new Vector3(-315, 65, 479.5f),
        0);

    this.AddPlane_(
        "HW_lefthallwall1",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(100, 160),
        new Vector3(50, 80, 450),
        90);
    this.AddPlane_(
        "HW_lefthallwall2",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(80, 160),
        new Vector3(50, 80, 360),
        90);
    this.AddPlane_(
        "HW_lefthallwall2_sliver",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(20, 160),
        new Vector3(50, 80, 310),
        90);
    this.AddPlane_(
        "HW_lefthallwallabovekitchendoor",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(60, 40),
        new Vector3(50, 140, 270),
        90);
    this.AddPlane_(
        "HW_lefthallwall3",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(40, 160),
        new Vector3(50, 80, 220),
        90);
    this.AddPlane_(
        "HW_lefthallwall4",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(102, 160),
        new Vector3(50, 80, 149),
        90);
    this.AddPlane_(
        "HW_lefthallwall_3_4_real",
        null,
        ColorId.LIVING_ROOM_FRONT_WALL,
        new Vector2(105, 160),
        new Vector3(40, 80, 175),
        90);
    this.AddPlane_(
        "HW_righthallwall1",
        null,
        ColorId.FOYER_WALL,
        new Vector2(100, 160),
        new Vector3(140, 80, 450),
        90);
    this.AddPlane_(
        "HW_righthallwall2",
        null,
        ColorId.FOYER_WALL,
        new Vector2(100, 160),
        new Vector3(140, 80, 350),
        90);
    this.AddPlane_(
        "HW_righthallwall3",
        null,
        ColorId.FOYER_WALL,
        new Vector2(100, 160),
        new Vector3(140, 80, 250),
        90);
    this.AddPlane_(
        "HW_righthallwall4",
        null,
        ColorId.FOYER_WALL,
        new Vector2(102, 160),
        new Vector3(140, 80, 149),
        90);
    this.AddPlane_(
        "bedroom door",
        FilmstripId.BEDROOM_DOOR,
        null,
        new Vector2(60, 130),
        new Vector3(95, 65, 450),
        0);
    this.AddPlane_(
        "HW_backwall1",
        null,
        ColorId.COLOR_0x33,
        new Vector2(20, 160),
        new Vector3(135, 80, 450),
        0);
    this.AddPlane_(
        "HW_backwall2",
        null,
        ColorId.COLOR_0x33,
        new Vector2(20, 160),
        new Vector3(55, 80, 450),
        0);
    this.AddPlane_(
        "HW_aboveBedroomDoor",
        null,
        ColorId.COLOR_0x33,
        new Vector2(60, 30),
        new Vector3(95, 145, 450),
        0);

    this.AddPlane_(
        "KI_rightwall1",
        null,
        ColorId.FOYER_WALL,
        new Vector2(86, 160),
        new Vector3(7, 80, 200),
        0);
    this.AddPlane_(
        "KI_rightwall2",
        null,
        ColorId.FOYER_WALL,
        new Vector2(100, 160),
        new Vector3(-85, 80, 200),
        0);
    this.AddPlane_(
        "KI_backwall1",
        null,
        ColorId.COLOR_0x33,
        new Vector2(100, 160),
        new Vector3(0, 80, 450),
        0);
    this.AddPlane_(
        "KI_backwall2",
        null,
        ColorId.COLOR_0x33,
        new Vector2(90, 160),
        new Vector3(-85, 80, 450),
        0);
    this.AddPlane_(
        "KI_longwallcabfront1",
        FilmstripId.WHITE_CABINET_DOOR,
        null,
        new Vector2(60, 50),
        new Vector3(-100, 25, 230),
        90);
    this.AddPlane_(
        "KI_longwallcabfront2",
        FilmstripId.WHITE_CABINET_DOOR,
        null,
        new Vector2(60, 50),
        new Vector3(-100, 25, 290),
        90);
    this.AddPlane_(
        "KI_longwallcabfront3",
        FilmstripId.WHITE_CABINET_DOOR,
        null,
        new Vector2(60, 50),
        new Vector3(-100, 25, 350),
        90);
    this.AddPlane_(
        "KI_longwallcabfront4",
        FilmstripId.WHITE_CABINET_DOOR,
        null,
        new Vector2(20, 50),
        new Vector3(-100, 25, 390),
        90);
    this.AddFloor_(
        "KI_longwallcabtop1",
        null,
        ColorId.WHITE,
        new Vector2(20, 60),
        new Vector3(-110, 50, 230));
    this.AddFloor_(
        "KI_longwallcabtop2",
        null,
        ColorId.WHITE,
        new Vector2(20, 60),
        new Vector3(-110, 50, 290));
    this.AddFloor_(
        "KI_longwallcabtop3",
        null,
        ColorId.WHITE,
        new Vector2(20, 60),
        new Vector3(-110, 50, 350));
    this.AddFloor_(
        "KI_longwallcabtop4",
        null,
        ColorId.WHITE,
        new Vector2(20, 60),
        new Vector3(-110, 50, 410));
    this.AddPlane_(
        "KI_backwallcabfront1",
        FilmstripId.WHITE_CABINET_DOOR,
        null,
        new Vector2(20, 50),
        new Vector3(-90, 25, 400),
        0);
    this.AddPlane_(
        "KI_backwallcabfront2",
        FilmstripId.WHITE_CABINET_DOOR,
        null,
        new Vector2(60, 50),
        new Vector3(-50, 25, 400),
        0);
    this.AddFloor_(
        "KI_backwallcabtop2",
        null,
        ColorId.WHITE,
        new Vector2(80, 40),
        new Vector3(-60, 50, 420));

    // NYC skyline backdrop drawn behind the windows (0x100632B0, Z = -1300).
    this.AddPlane_(
        "nyc1",
        FilmstripId.NYC,
        null,
        new Vector2(600, 600),
        new Vector3(-300, 100, -1300),
        0);
    this.AddPlane_(
        "nyc2",
        FilmstripId.NYC,
        null,
        new Vector2(600, 600),
        new Vector3(300, 100, -1300),
        0);

    this.AddPlane_(
        "KI_fridgeside1",
        null,
        ColorId.FRIDGE,
        new Vector2(60, 120),
        new Vector3(-20, 60, 430),
        90);
    this.AddPlane_(
        "KI_fridgeside2",
        null,
        ColorId.FRIDGE,
        new Vector2(60, 120),
        new Vector3(40, 60, 430),
        90);
    this.AddPlane_(
        "KI_fridgefront1",
        null,
        ColorId.FRIDGE,
        new Vector2(60, 40),
        new Vector3(10, 100, 400),
        0);
    this.AddPlane_(
        "KI_fridgefront2",
        null,
        ColorId.FRIDGE,
        new Vector2(60, 72),
        new Vector3(10, 44, 400),
        0);
    this.AddPlane_(
        "KI_fridgefrontbottom",
        null,
        ColorId.FRIDGE_BOTTOM,
        new Vector2(60, 8),
        new Vector3(10, 4, 401),
        0);

    this.AddFloor_(
        "ceiling1",
        null,
        ColorId.CEILING,
        new Vector2(500, 600),
        new Vector3(-250, 160, 300));
    this.AddFloor_(
        "ceiling2",
        null,
        ColorId.CEILING,
        new Vector2(500, 600),
        new Vector3(250, 160, 300));
    this.AddFloor_(
        "ceiling3",
        null,
        ColorId.CEILING,
        new Vector2(500, 600),
        new Vector3(-250, 160, -300));
    this.AddFloor_(
        "ceiling4",
        null,
        ColorId.CEILING,
        new Vector2(500, 600),
        new Vector3(250, 160, -300));

    this.AddFloor_(
        "floor1",
        null,
        ColorId.FLOOR,
        new Vector2(500, 600),
        new Vector3(-250, 0, 300));
    this.AddFloor_(
        "floor2",
        null,
        ColorId.FLOOR,
        new Vector2(500, 600),
        new Vector3(250, 0, 300));
    this.AddFloor_(
        "floor3",
        null,
        ColorId.FLOOR,
        new Vector2(500, 600),
        new Vector3(-250, 0, -300));
    this.AddFloor_(
        "floor4",
        null,
        ColorId.FLOOR,
        new Vector2(500, 600),
        new Vector3(250, 0, -300));

    this.AddFloor_(
        "rug",
        FilmstripId.RUG,
        null,
        new Vector2(50, 100),
        new Vector3(85, 3, -350));
  }

  private void AddSprites_() {
    this.AddSprite_(
        "plant",
        FilmstripId.PLANT,
        new Vector2(120),
        new Vector3(160, 60, 65));
    /* Initially hidden (b10 == 0):
    this.AddSprite_(
        "ashtray",
        FilmstripId.ASHTRAY,
        new Vector2(10, 5),
        new Vector3(165, 60, 10));
    */
    this.AddSprite_(
        "phone",
        FilmstripId.PHONE,
        new Vector2(16),
        new Vector3(145, 60, -60));
    this.AddSprite_(
        "answering machine",
        FilmstripId.ANSWERING_MACHINE,
        new Vector2(16),
        new Vector3(170, 60, -70));
    this.AddSprite_(
        "red wine bottle",
        FilmstripId.RED_WINE_BOTTLE,
        new Vector2(25),
        new Vector3(-185, 80, -108));
    this.AddSprite_(
        "white wine bottle",
        FilmstripId.WHITE_WINE_BOTTLE,
        new Vector2(25),
        new Vector3(-193, 80, -112));
    this.AddSprite_("martini glass 1",
                    FilmstripId.MARTINI_GLASS,
                    new Vector2(12),
                    new Vector3(-184, 41, -274));
    this.AddSprite_("martini glass 2",
                    FilmstripId.MARTINI_GLASS,
                    new Vector2(12),
                    new Vector3(-183, 41, -286));
    this.AddSprite_("martini glass 3",
                    FilmstripId.MARTINI_GLASS,
                    new Vector2(12),
                    new Vector3(-183.5f, 41, -297));
    this.AddSprite_("martini glass 4",
                    FilmstripId.MARTINI_GLASS,
                    new Vector2(12),
                    new Vector3(-183f, 41, -308));
    /* Initially hidden (b10 == 0):
    this.AddSprite_("bar_redwinebottle",
                    FilmstripId.RED_WINE_BOTTLE,
                    new Vector2(25),
                    new Vector3(-100));
    this.AddSprite_("bar_whitewinebottle",
                    FilmstripId.WHITE_WINE_BOTTLE,
                    new Vector2(25),
                    new Vector3(-100));
    this.AddSprite_("player's drink",
                    FilmstripId.PLAYERS_DRINK,
                    new Vector2(12),
                    new Vector3(-170f, 73, -110));
    this.AddSprite_("Trip's drink",
                    FilmstripId.PLAYERS_DRINK,
                    new Vector2(12),
                    new Vector3(-100));
    this.AddSprite_("Grace's drink",
                    FilmstripId.CLASSIC_MARTINI,
                    new Vector2(12),
                    new Vector3(-100));
    */

    this.AddPlane_(
        "big abstract painting",
        FilmstripId.PAINTING_1,
        null,
        new Vector2(52, 70),
        new Vector3(190, 100, -380),
        90);
    this.AddPlane_(
        "little painting",
        FilmstripId.LITTLE_PAINTING,
        null,
        new Vector2(20, 32),
        new Vector3(190, 118, -335),
        90);
    /* Initially hidden (b10 == 0):
    this.AddPlane_(
        "maoPainting",
        FilmstripId.LITTLE_PAINTING,
        null,
        new Vector2(40, 50),
        new Vector3(215, 100, 400),
        270);
    */
    this.AddPlane_(
        "wedding photo",
        FilmstripId.WEDDING_PHOTO,
        null,
        new Vector2(60, 70),
        new Vector3(190, 90, -145),
        90);
    this.AddPlane_(
        "italy picture",
        FilmstripId.TUSCANY,
        null,
        new Vector2(32),
        new Vector3(-199, 90, -60),
        270);
    this.AddPlane_(
        "wedding gown sketch",
        FilmstripId.GOWN_SKETCH_1,
        null,
        new Vector2(32),
        new Vector3(190, 90, 0),
        90);
    this.AddPlane_(
        "wedding gown post its",
        FilmstripId.POST_ITS,
        null,
        new Vector2(36),
        new Vector3(190, 50, -28),
        90);
    /* Initially hidden (b10 == 0):
    this.AddPlane_(
        "wedding gown sketch 3",
        FilmstripId.GOWN_SKETCH_1,
        null,
        new Vector2(25),
        new Vector3(160, 58, -60),
        new Vector3(90, 0, 0));
    */
    this.AddPlane_(
        "wedding gown sketch 4",
        FilmstripId.GOWN_SKETCH_4,
        null,
        new Vector2(30),
        new Vector3(190, 83, -35),
        90);
    /* Initially hidden (b10 == 0):
    this.AddPlane_(
        "tuxedosketch1",
        FilmstripId.GOWN_SKETCH_1,
        null,
        new Vector2(32),
        new Vector3(190, 95, 25),
        90);
    this.AddPlane_(
        "tuxedosketch2",
        FilmstripId.GOWN_SKETCH_1,
        null,
        new Vector2(25),
        new Vector3(160, 58, -15),
        new Vector3(90, 0, 0));
    */
    this.AddSprite_(
        "advice ball",
        FilmstripId.EIGHT_BALL,
        new Vector2(8),
        new Vector3(-149, 71, -170));
    /* Initially hidden (b10 == 0):
    this.AddSprite_(
        "advice ball message",
        FilmstripId.EIGHT_BALL_MESSAGE,
        new Vector2(5),
        Vector3.Zero);
    */
    this.AddSprite_(
        "brass bull",
        FilmstripId.BRASS_BULL,
        new Vector2(16),
        new Vector3(-185, 75, -300));
    this.AddSprite_(
        "trinket 1",
        FilmstripId.TRINKET_1,
        new Vector2(28),
        new Vector3(-185, 48, -450));
    this.AddSprite_(
        "trinket 2",
        FilmstripId.TRINKET_2,
        new Vector2(28),
        new Vector3(-186, 48, -425));
    this.AddSprite_(
        "trinket 3",
        FilmstripId.TRINKET_3,
        new Vector2(20),
        new Vector3(-184.5f, 46, -400));
    this.AddSprite_(
        "trinket 4",
        FilmstripId.TRINKET_4,
        new Vector2(16),
        new Vector3(-185, 75, -443));
    this.AddSprite_(
        "trinket 5",
        FilmstripId.TRINKET_5,
        new Vector2(16),
        new Vector3(-186, 75, -405));
    this.AddSprite_(
        "trinket 6",
        FilmstripId.TRINKET_6,
        new Vector2(20),
        new Vector3(-186, 98, -399));
    this.AddSprite_(
        "trinket 7",
        FilmstripId.TRINKET_7,
        new Vector2(16),
        new Vector3(-186, 96, -424));
    this.AddSprite_(
        "trinket 8",
        FilmstripId.TRINKET_8,
        new Vector2(16),
        new Vector3(-186, 96, -450));
  }

  private void AddSprite_(
      string meshName,
      FilmstripId filmstripId,
      Vector2 widthAndHeight,
      Vector3 position) {
    var bone = this.Model.Skeleton.Root.AddChild(position);
    bone.AlwaysFaceTowardsCamera(FaceTowardsCameraType.YAW_ONLY,
                                 QuaternionUtil.CreateZyxRadians(
                                     -MathF.PI / 2,
                                     0,
                                     0));

    var material = this.lazyMaterials_[(filmstripId, null, true)];

    var (width, height) = (widthAndHeight.X, widthAndHeight.Y);

    var ul = new Vector3(-width / 2, height / 2, 0);
    var ur = new Vector3(width / 2, height / 2, 0);
    var lr = new Vector3(width / 2, -height / 2, 0);
    var ll = new Vector3(-width / 2, -height / 2, 0);

    var skin = this.Model.Skin;
    var mesh = skin.AddMesh();
    mesh.Name = meshName;
    mesh.AddSimpleQuad(skin,
                       (ul, new Vector2(0, 0), null),
                       (ur, new Vector2(1, 0), null),
                       (lr, new Vector2(1, 1), null),
                       (ll, new Vector2(0, 1), null),
                       material,
                       bone);
  }

  private void AddPlane_(
      string meshName,
      FilmstripId? filmstripId,
      ColorId? colorId,
      in Vector2 widthAndHeight,
      Vector3 position,
      float yDegrees)
    => this.AddPlane_(meshName,
                      filmstripId,
                      colorId,
                      widthAndHeight,
                      position,
                      new Vector3(0, yDegrees, 0));

  private void AddPlane_(
      string meshName,
      FilmstripId? filmstripId,
      ColorId? colorId,
      in Vector2 widthAndHeight,
      Vector3 position,
      Vector3 rotationDegrees) {
    var material = this.lazyMaterials_[(filmstripId, colorId, false)];

    var (width, height) = (widthAndHeight.X, widthAndHeight.Y);

    // Matches RotateVertices (0x100B01E0): glRotatef(X), glRotatef(Y), glRotatef(Z).
    var rotX = rotationDegrees.X * MathF.PI / 180;
    var rotY = rotationDegrees.Y * MathF.PI / 180;
    var rotZ = rotationDegrees.Z * MathF.PI / 180;
    var rotMatrix = Matrix4x4.CreateRotationZ(rotZ) *
                    Matrix4x4.CreateRotationY(rotY) *
                    Matrix4x4.CreateRotationX(rotX);

    var ul = position + Vector3.Transform(new Vector3(-width / 2, height / 2, 0), rotMatrix);
    var ur = position + Vector3.Transform(new Vector3(width / 2, height / 2, 0), rotMatrix);
    var lr = position + Vector3.Transform(new Vector3(width / 2, -height / 2, 0), rotMatrix);
    var ll = position + Vector3.Transform(new Vector3(-width / 2, -height / 2, 0), rotMatrix);

    var skin = this.Model.Skin;
    var mesh = skin.AddMesh();
    mesh.Name = meshName;
    mesh.AddSimpleQuad(skin,
                       (ul, new Vector2(1, 0), null),
                       (ur, new Vector2(0, 0), null),
                       (lr, new Vector2(0, 1), null),
                       (ll, new Vector2(1, 1), null),
                       material);
  }

  private void AddFloor_(
      string meshName,
      FilmstripId? filmstripId,
      ColorId? colorId,
      in Vector2 widthAndHeight,
      Vector3 position)
    => this.AddPlane_(meshName,
                      filmstripId,
                      colorId,
                      widthAndHeight,
                      position,
                      new Vector3(90, 0, 0));
}