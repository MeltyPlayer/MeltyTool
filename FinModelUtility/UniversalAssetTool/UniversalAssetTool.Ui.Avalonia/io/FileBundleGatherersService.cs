using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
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
  private static
      IReadOnlyList<(INamedFileBundleGatherer gatherer,
          IPercentageProgress progress)> gatherersAndProgresses_;

  public static ValueFractionProgress StartExtracting() {
    var valueFractionProgress = new ValueFractionProgress();
    var loadingProgress = valueFractionProgress.AsValueless();

    // Defer starting the parallel CPU/disk gather until the window has
    // constructed and opened so gatherer threads don't contend with XAML
    // loading and initial layout.
    Dispatcher.UIThread.Post(() => FinTask.Run(() => {
      var rootDirectory = new RootFileBundleGatherer()
          .GatherAllFiles(
              loadingProgress,
              out var gatherersAndProgresses);
      gatherersAndProgresses_ = gatherersAndProgresses;

      var rootSubdirs = BuildRootSubdirNodes_(rootDirectory);
      var autoCompleteItems
          = FileBundleTreeViewModel.BuildAutoCompleteItems(rootSubdirs);

      // TreeDataGrid columns derive from AvaloniaObject and must be created on
      // the UI thread.
      Dispatcher.UIThread.Post(() => {
        var fileTreeViewModel
            = CreateFileTreeViewModel_(rootSubdirs, autoCompleteItems);
        valueFractionProgress.ReportCompletion(fileTreeViewModel);
      });
    }), DispatcherPriority.Loaded);

    return valueFractionProgress;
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
      INode<IFileBundle>[] rootSubdirs,
      string[] autoCompleteItems) {
    var viewModel = new FileBundleTreeViewModel(rootSubdirs, autoCompleteItems);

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
                = gatherersAndProgresses_
                  .Select(t => new FileBundleGathererProgressViewModel(
                              t.gatherer.Name,
                              t.progress))
                  .ToArray()
        }
    });
  }
}