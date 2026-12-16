using fin.io;
using fin.model.io;
using fin.util.enumerables;

namespace sysdolphin.api;

public sealed class MeleeModelFileBundle 
    : IModelFileBundle<MeleeModelFileBundle, MeleeModelImporter> {
  public IReadOnlyTreeFile MainFile => this.PrimaryDatFile;
  public required IReadOnlyTreeFile PrimaryDatFile { get; init; }
  public IReadOnlyTreeFile? AnimationDatFile { get; init; }
  public IReadOnlyTreeFile? FighterDatFile { get; init; }
  public IReadOnlyTreeFile? PlCoDatFile { get; init; }
  public IReadOnlyTreeFile? KirbyCopyDatFile { get; init; }

  public IEnumerable<IReadOnlyStandaloneFile> Files
    => this.MainFile.Yield()
           .ConcatIfNonnull(this.AnimationDatFile)
           .ConcatIfNonnull(this.FighterDatFile)
           .ConcatIfNonnull(this.PlCoDatFile)
           .ConcatIfNonnull(this.KirbyCopyDatFile);
}