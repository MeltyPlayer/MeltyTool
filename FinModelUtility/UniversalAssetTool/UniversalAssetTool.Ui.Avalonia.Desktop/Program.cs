using System;

using Avalonia;

using fin.services;
using fin.ui.avalonia;
using fin.ui.avalonia.util;
using fin.util.tasks;

using uni.cli;
using uni.ui.avalonia.startup;

namespace uni.ui.avalonia.desktop;

class Program {
  // Initialization code. Don't use any Avalonia, third-party APIs or any
  // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
  // yet and stuff might break.
  [STAThread]
  public static void Main(string[] args) {
    AvaloniaUiUtil.Initialize();

    Cli.Run(args,
            () => {
              try {
                StartupPipeline.Instance
                               .RegisterModule(
                                   new UniversalAssetToolStartupModule())
                               .StartPhase(StartupPhase.BACKGROUND_PRE_UI);
                BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
              } catch (Exception e) {
                ExceptionService.HandleException(e, null);
              }
            });
  }

  // Avalonia configuration, don't remove; also used by visual designer.
  public static AppBuilder BuildAvaloniaApp()
    => AppBuilderUtil.CreateFor<App>();
}