using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Threading;

using fin.io.bundles;
using fin.util.progress;
using fin.util.tasks;

using uni.games;
using uni.services;
using uni.ui.avalonia.common.progress;
using uni.ui.avalonia.common.treeViews;
using uni.ui.avalonia.util;
using uni.ui.winforms.common.fileTreeView;

namespace uni.ui.avalonia.io;

public static class FileBundleGatherersService {
  private static readonly Lock STATE_LOCK_ = new();

  private static ValueFractionProgress? activeProgress_;
  private static
      Task<(INode<IFileBundle>[] rootSubdirs, Task<string[]> autoCompleteTask)>?
      gatherTask_;
  private static bool uiHooked_;

  private static volatile
      IReadOnlyList<(INamedFileBundleGatherer gatherer,
          IPercentageProgress progress)>? gatherersAndProgresses_;

  internal static void StartBackgroundWarmup(int? maxDegreeOfParallelism = null)
    => EnsureBackgroundGatherStarted_(maxDegreeOfParallelism);

  public static ValueFractionProgress StartExtracting() {
    ValueFractionProgress progress;
    Task<(INode<IFileBundle>[] rootSubdirs, Task<string[]> autoCompleteTask)> task;
    bool shouldAttachUi;

    lock (STATE_LOCK_) {
      (progress, task) = EnsureBackgroundGatherStartedLocked_(null);
      shouldAttachUi = !uiHooked_;
      uiHooked_ = true;
    }

    if (shouldAttachUi) {
      AttachUiCompletion_(progress, task);
    }

    return progress;
  }

  private static void EnsureBackgroundGatherStarted_(int? maxDegreeOfParallelism) {
    lock (STATE_LOCK_) {
      EnsureBackgroundGatherStartedLocked_(maxDegreeOfParallelism);
    }
  }

  private static (
      ValueFractionProgress progress,
      Task<(INode<IFileBundle>[] rootSubdirs, Task<string[]> autoCompleteTask)> task)
      EnsureBackgroundGatherStartedLocked_(int? maxDegreeOfParallelism) {
    if (activeProgress_ != null && gatherTask_ != null) {
      return (activeProgress_, gatherTask_);
    }

    var valueFractionProgress = new ValueFractionProgress();
    var task = FinTask.Run(
        () => GatherOnBackground_(valueFractionProgress,
                                  maxDegreeOfParallelism));
    activeProgress_ = valueFractionProgress;
    gatherTask_ = task;
    return (valueFractionProgress, task);
  }

  private static
      (INode<IFileBundle>[] rootSubdirs, Task<string[]> autoCompleteTask)
      GatherOnBackground_(
          ValueFractionProgress valueFractionProgress,
          int? maxDegreeOfParallelism) {
    var scaledLoadingProgress
        = valueFractionProgress.AsValueless().Scale(0f, 0.96f);

    var rootDirectory = new RootFileBundleGatherer().GatherAllFiles(
        scaledLoadingProgress,
        gatherers => gatherersAndProgresses_ = gatherers,
        out var gatherersAndProgresses,
        maxDegreeOfParallelism);
    gatherersAndProgresses_ = gatherersAndProgresses;

    var rootSubdirs = BuildRootSubdirNodes_(rootDirectory);
    valueFractionProgress.ReportProgress(0.99f);

    var autoCompleteTask = FinTask.Run(
        () => FileBundleTreeViewModel.BuildAutoCompleteItems(rootSubdirs));
    return (rootSubdirs, autoCompleteTask);
  }

  private static void AttachUiCompletion_(
      ValueFractionProgress progress,
      Task<(INode<IFileBundle>[] rootSubdirs, Task<string[]> autoCompleteTask)> task) {
    if (task.IsCompletedSuccessfully) {
      Dispatcher.UIThread.Post(
          () => CompleteOnUiThread_(progress, task.Result),
          DispatcherPriority.Loaded);
      return;
    }

    var uiLoaded = false;
    Dispatcher.UIThread.Post(
        () => { uiLoaded = true; },
        DispatcherPriority.Loaded);

    _ = task.ContinueWith(
        completedTask => {
          var result = completedTask.GetAwaiter().GetResult();
          Dispatcher.UIThread.Post(
              () => CompleteOnUiThread_(progress, result),
              uiLoaded
                  ? DispatcherPriority.Normal
                  : DispatcherPriority.Loaded);
        },
        TaskScheduler.Default);
  }

  private static void CompleteOnUiThread_(
      ValueFractionProgress progress,
      (INode<IFileBundle>[] rootSubdirs, Task<string[]> autoCompleteTask) result) {
    var (rootSubdirs, autoCompleteTask) = result;
    // TreeDataGrid columns derive from AvaloniaObject and must be created on
    // the UI thread.
    var fileTreeViewModel = CreateFileTreeViewModel_(rootSubdirs);
    progress.ReportCompletion(fileTreeViewModel);

    if (autoCompleteTask.IsCompletedSuccessfully) {
      var items = autoCompleteTask.Result;
      Dispatcher.UIThread.Post(
          () => fileTreeViewModel.AutoCompleteItems = items,
          DispatcherPriority.ApplicationIdle);
    } else {
      _ = autoCompleteTask.ContinueWith(
          t => {
            var items = t.GetAwaiter().GetResult();
            Dispatcher.UIThread.Post(
                () => fileTreeViewModel.AutoCompleteItems = items,
                DispatcherPriority.ApplicationIdle);
          },
          TaskScheduler.Default);
    }
  }

  private static INode<IFileBundle>[] BuildRootSubdirNodes_(
      IFileBundleDirectory directoryRoot) {
    var subdirs = directoryRoot.Subdirs;
    var rootSubdirs = new INode<IFileBundle>[subdirs.Count];
    for (var i = 0; i < subdirs.Count; ++i) {
      rootSubdirs[i] = CreateDirectoryNode_(subdirs[i]);
    }
    return rootSubdirs;
  }

  private static FileBundleTreeViewModel CreateFileTreeViewModel_(
      INode<IFileBundle>[] rootSubdirs) {
    var viewModel = new FileBundleTreeViewModel(rootSubdirs,
                                                deferAutoComplete: true);

    viewModel.NodeSelected
        += (_, node) => {
          switch (node) {
            case FileBundleLeafNode leafNode: {
              if (leafNode.Parent != null) {
                SelectedFileTreeDirectoryService.SelectFileTreeDirectory(
                    leafNode.Parent);
              }
              FileBundleService.OpenFileBundle(leafNode, leafNode.Value);
              break;
            }
            case IFileTreeParentNode parentNode: {
              SelectedFileTreeDirectoryService.SelectFileTreeDirectory(
                  parentNode);
              break;
            }
          }
        };

    return viewModel;
  }

  private static INode<IFileBundle> CreateDirectoryNode_(
      IFileBundleDirectory directory,
      List<string>? parts = null) {
    var subdirs = directory.Subdirs;
    var fileBundles = directory.FileBundles;

    var subdirCount = subdirs.Count;
    var fileBundlesCount = fileBundles.Count;

    if (subdirCount + fileBundlesCount == 1) {
      parts ??= new List<string>();
      parts.Add(directory.Name);

      return subdirCount == 1
          ? CreateDirectoryNode_(subdirs[0], parts)
          : CreateFileNode_(fileBundles[0], parts);
    }

    string text = directory.Name;
    if (parts != null) {
      parts.Add(text);
      text = string.Join('/', parts);
    }

    var subnodes = new INode<IFileBundle>[subdirCount + fileBundlesCount];
    var i = 0;
    for (var d = 0; d < subdirCount; ++d) {
      subnodes[i++] = CreateDirectoryNode_(subdirs[d]);
    }
    for (var f = 0; f < fileBundlesCount; ++f) {
      subnodes[i++] = CreateFileNode_(fileBundles[f]);
    }

    return new FileBundleDirectoryNode(text, subnodes);
  }

  private static INode<IFileBundle> CreateFileNode_(
      IFileBundle fileBundle,
      List<string>? parts = null) {
    var displayName = fileBundle.DisplayName.ToString();

    string? text = null;
    if (parts != null) {
      parts.Add(displayName);
      text = string.Join('/', parts);
    }

    var label = text ?? displayName;
    return new FileBundleLeafNode(label, fileBundle);
  }

  public static void ShowExtractorProgressWindow(Visual visual) {
    visual.ShowNewWindow(() => new FileBundleGatherersProgressWindow {
        DataContext = new FileBundleGatherersProgressViewModel {
            FileBundleGatherers
                = (gatherersAndProgresses_ ?? [])
                  .Select(t => new FileBundleGathererProgressViewModel(
                              t.gatherer.Name,
                              t.progress))
                  .ToArray()
        }
    });
  }
}