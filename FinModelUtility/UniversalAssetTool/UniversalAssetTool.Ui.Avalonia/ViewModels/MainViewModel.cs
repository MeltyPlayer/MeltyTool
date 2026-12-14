using System;
using System.Linq;
using System.Threading.Tasks;

using Avalonia.Threading;

using fin.model;
using fin.scene;
using fin.ui;
using fin.ui.avalonia.images;
using fin.ui.rendering;
using fin.util.tasks;
using fin.util.types;

using ReactiveUI;

using uni.services;
using uni.ui.avalonia.common.progress;
using uni.ui.avalonia.common.treeViews;
using uni.ui.avalonia.io;
using uni.ui.avalonia.resources.audio;
using uni.ui.avalonia.resources.model;
using uni.ui.avalonia.resources.scene;
using uni.ui.avalonia.toolbars;

namespace uni.ui.avalonia.ViewModels;

public sealed class MainViewModelForDesigner {
  public ProgressPanelViewModel FileBundleTreeAsyncPanelViewModel { get; }

  public AudioPlayerPanelViewModel AudioPlayerPanel { get; } = new();

  public ModelPanelViewModel ModelPanel { get; }
    = new ModelPanelViewModelForDesigner();

  public FileBundleToolbarModel FileBundleToolbar { get; }
    = new FileBundleToolbarModelForDesigner();

  public MainViewModelForDesigner() {
    var progress = new ValueFractionProgress();

    var secondsToWait = 3;
    var start = DateTime.Now;

    FinTask.Run(async () => {
      DateTime current;
      double elapsedSeconds;
      do {
        current = DateTime.Now;
        elapsedSeconds = (current - start).TotalSeconds;
        progress.ReportProgress(
            Math.Clamp((float) (elapsedSeconds / secondsToWait), 0, 1));

        await Task.Delay(50);
      } while (elapsedSeconds < secondsToWait);

      var fileTreeViewModel = new FileBundleTreeViewModelForDesigner();
      progress.ReportCompletion(fileTreeViewModel);
    });

    this.FileBundleTreeAsyncPanelViewModel = new ProgressPanelViewModel
        { Progress = progress };
  }
}

public sealed class MainViewModel : BViewModel {
  public AudioPlayerPanelViewModel AudioPlayerPanel { get; } = new();

  public MainViewModel() {
    this.FileBundleTreeAsyncPanelViewModel = new ProgressPanelViewModel {
        Progress = FileBundleGatherersService.StartExtracting()
    };

    SceneInstanceService.OnSceneInstanceOpened
        += (_, sceneInstance) => Dispatcher.UIThread.Invoke(() => {
          AvaloniaBitmapUtil.ClearCache();
          SelectedServiceUtils.SelectableType = SelectableType.NONE;

          var fileBundle = sceneInstance.Definition.FileBundle;
          this.FileBundleToolbar = new FileBundleToolbarModel {
              FileName = fileBundle?.DisplayFullPath.ToString(),
          };

          ContextService.SetCurrentFileBundle(fileBundle);

          var animatableModels
              = sceneInstance.EnumerateAllNonSkyboxAnimatableModels().ToArray();
          if (animatableModels.Length == 1) {
            var animatableModel = animatableModels.Single();
            var model = animatableModel.Model;
            var animationPlaybackManager
                = animatableModel.AnimationPlaybackManager;

            var modelPanelViewModel = new ModelPanelViewModel { Model = model };

            var animationsPanel = modelPanelViewModel.AnimationsPanel;
            animationsPanel.AnimationPlaybackManager
                = animationPlaybackManager;
            animationsPanel.SelectAnimation(animatableModel.Animation);
            animationsPanel.OnAnimationSelected
                += (_, animation)
                    => animatableModel.Animation
                        = animation as IReadOnlyModelAnimation;

            this.ResourcePanel = modelPanelViewModel;
          } else {
            this.ResourcePanel = new ScenePanelViewModel {
                Scene = sceneInstance.Definition
            };
          }
        });

    AudioPlaylistService.OnPlaylistUpdated
        += playlist => { this.AudioPlayerPanel.AudioFileBundles = playlist; };
  }

  public ProgressPanelViewModel FileBundleTreeAsyncPanelViewModel {
    get;
    private set
      => this.RaiseAndSetIfChanged(ref field,
                                   value);
  }

  public FileBundleToolbarModel FileBundleToolbar {
    get;
    set => this.RaiseAndSetIfChanged(ref field, value);
  }

  [UnionCandidate]
  public IViewModelBase? ResourcePanel {
    get;
    private set => this.RaiseAndSetIfChanged(
        ref field,
        value);
  }
}