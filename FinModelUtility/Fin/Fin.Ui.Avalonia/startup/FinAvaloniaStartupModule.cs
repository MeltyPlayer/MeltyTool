using fin.image;
using fin.ui.avalonia.gl;
using fin.util.tasks;

namespace fin.ui.avalonia.startup;

public sealed class FinAvaloniaStartupModule : IStartupModule {
  public void RegisterTasks(StartupPipeline pipeline) {
    pipeline.Register(new ImageSharpWarmupTask());
    pipeline.Register(new D3d11DevicePrewarmTask());
    pipeline.Register(new OpenGlPrewarmTask());
  }
}

