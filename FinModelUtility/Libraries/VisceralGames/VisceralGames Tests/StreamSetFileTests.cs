using System.Threading.Tasks;

using fin.testing;

using schema.binary;

using visceral.schema.bigfile;
using visceral.schema.str;
using visceral.schema.str.content;

using FileInfo = visceral.schema.str.content.FileInfo;

namespace visceral.schema;

public sealed class StreamSetFileTests {
  [Test]
  public async Task TestStreamSetFileAndContentBlockRoundTrip() {
    var streamSet = new StreamSetFile {
        Unknown00 = 2,
        Unknown02 = 259,
    };

    streamSet.Contents.Add(new OptionsBlock {
        Data = [0x01, 0x02, 0x03, 0x04],
    });
    streamSet.Contents.Add(new ContentBlock {
        ContentType = ContentType.Header,
        Data = new FileInfo {
            Build = FileBuild.Geometry,
            Alignment = 16,
            Flags = 1,
            Type = 0x11223344,
            Unknown0C = 0x55667788,
            Type2 = 2,
            Unknown14 = 3,
            Unknown18 = 0xDEADBEEF,
            TotalSize = 64,
            BaseName = "base_name",
            FileName = "path/to/file.geo",
            TypeName = "geo",
        },
    });
    streamSet.Contents.Add(new ContentBlock {
        ContentType = ContentType.Data,
        Data = new UncompressedData {
            Bytes = [10, 20, 30, 40, 50],
        },
    });
    streamSet.Contents.Add(new ContentBlock {
        ContentType = ContentType.CompressedData,
        Data = new RefPackCompressedData {
            RawBytes = [0x10, 0xFB, 0x00, 0x01],
        },
    });
    streamSet.Contents.Add(new PaddingBlock {
        Data = [0x00, 0x00, 0x00, 0x00],
    });

    await SchemaTesting.WritesAndReadsIdentically(
        streamSet,
        Endianness.LittleEndian);
  }

  [Test]
  public async Task TestBighRoundTrip() {
    var bigh = new Bigh {
        HeaderSize = 32,
        EntryInfos = [
            new BighEntryInfo { Offset = 0x100, Size = 0x200, NameHash = 0xAABBCCDD },
            new BighEntryInfo { Offset = 0x300, Size = 0x400, NameHash = 0x11223344 },
        ],
    };

    await SchemaTesting.WritesAndReadsIdentically(
        bigh,
        Endianness.BigEndian);
  }
}
