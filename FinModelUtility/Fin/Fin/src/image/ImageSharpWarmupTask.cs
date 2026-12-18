using System.Threading.Tasks;

using fin.util.tasks;

namespace fin.image;

/// <summary>
///   Warms up SixLabors.ImageSharp PNG encoding in the background so startup
///   does not pay JIT/codec initialization costs synchronously on the main thread.
/// </summary>
public sealed class ImageSharpWarmupTask : BStartupTask {
  public override string Name => "ImageSharpWarmup";

  protected override Task ExecuteAsync() {
    FinImage.WarmupPngEncoder();
    return Task.CompletedTask;
  }
}

