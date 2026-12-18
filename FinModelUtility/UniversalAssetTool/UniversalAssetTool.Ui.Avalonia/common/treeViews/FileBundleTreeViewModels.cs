using System;
using System.Collections.Generic;
using System.Linq;

using Avalonia.Controls;
using Avalonia.Layout;

using fin.audio.io.importers.ogg;
using fin.data.queues;
using fin.io;
using fin.io.bundles;
using fin.ui;
using fin.ui.avalonia.trees;
using fin.util.asserts;
using fin.util.io;

using grezzo.api;

using Material.Icons;
using Material.Icons.Avalonia;

using ObservableCollections;

using ReactiveUI;

using uni.ui.winforms.common.fileTreeView;


namespace uni.ui.avalonia.common.treeViews;

using IFileBundleNode = INode<IFileBundle>;

// Top-level view model types
public class FileBundleTreeViewModel
    : BViewModel, IFilterTreeViewViewModel<IFileBundle> {
  private readonly IReadOnlyList<IFileBundleNode> nodes_;

  public ISynchronizedView<IFileBundleNode, IFileBundleNode> FilteredNodes { get;
  }

  public FileBundleTreeViewModel(
      IReadOnlyList<IFileBundleNode> nodes,
      string[]? autoCompleteItems = null,
      bool deferAutoComplete = false) {
    this.nodes_ = nodes;

    this.AutoCompleteItems = autoCompleteItems ??
        (deferAutoComplete ? [] : BuildAutoCompleteItems(nodes));

    var obsList = new ObservableList<IFileBundleNode>(nodes);
    this.FilteredNodes = obsList.CreateView(t => t);

    this.Source = TreeDataGridUtil.CreateSource(
        new TreeDataGridSourceParams<IFileBundleNode> {
            RootNodes = this.FilteredNodes,
            ChildSelector = x => x.FilteredSubNodes,
            HasChildren = x => x.HasChildren,
            OnSelectionChanged = this.ChangeSelection,
            Template = x => {
              if (x == null) {
                return null;
              }

              var textBlock = new TextBlock {
                  Text = x.Label,
                  Classes = { "regular" }
              };

              if (x.Icon == null) {
                return textBlock;
              }

              var icon = new MaterialIcon {
                  Kind = x.Icon.Value,
                  Height = 16,
                  Width = 32,
              };

              var stackPanel = new StackPanel {
                  Orientation = Orientation.Horizontal,
              };
              stackPanel.Children.AddRange([icon, textBlock]);

              var annotatedFileBundle = x.Value;
              var contextMenu = new ContextMenu();
              {
                var openInExplorerItem = new MenuItem {
                    Header = "Show in Explorer",
                    IsEnabled = annotatedFileBundle.MainFile != null
                };
                openInExplorerItem.Click += (_, _) => {
                  if (annotatedFileBundle.MainFile != null) {
                    ExplorerUtil.OpenInExplorer(
                        annotatedFileBundle.MainFile);
                  }
                };
                contextMenu.Items.Add(openInExplorerItem);
              }
              stackPanel.ContextMenu = contextMenu;

              return stackPanel;
            }
        });

    this.Source.ShowColumnHeaders = false;
    this.Source.CanUserResizeColumns = false;
  }

  public HierarchicalTreeDataGridSource<IFileBundleNode> Source { get;
    private set;
  }

  public static string[] BuildAutoCompleteItems(
      IReadOnlyList<IFileBundleNode> nodes) {
    var autoCompleteItems = new HashSet<string>();
    var nodeQueue = new FinQueue<IFileBundleNode>(nodes);
    while (nodeQueue.TryDequeue(out IFileBundleNode node)) {
      var file = node.Value;
      if (file != null) {
        autoCompleteItems.Add(file.DisplayFullPath.ToString());
      } else {
        autoCompleteItems.Add(node.Label);
      }

      if (node is FileBundleDirectoryNode dirNode) {
        if (dirNode.SubNodes != null) {
          nodeQueue.Enqueue(dirNode.SubNodes);
        }
      } else if (node.FilteredSubNodes != null) {
        nodeQueue.Enqueue(node.FilteredSubNodes);
      }
    }

    return autoCompleteItems.ToArray();
  }

  public string[] AutoCompleteItems {
    get;
    set => this.RaiseAndSetIfChanged(ref field, value);
  }

  public event EventHandler<IFileBundleNode>? NodeSelected;

  public void ChangeSelection(INode node)
    => this.NodeSelected?.Invoke(this, Asserts.AsA<IFileBundleNode>(node));

  public void UpdateFilter(string? text) {
    var filter = FileBundleFilter.FromText(text);

    foreach (var node in this.nodes_) {
      node.Filter = filter;
    }

    if (filter == null) {
      this.FilteredNodes.ResetFilter();
    } else {
      this.FilteredNodes.AttachFilter(n => n.InFilter);
    }

    this.Source.Items = this.FilteredNodes;
  }
}

public sealed class FileBundleTreeViewModelForDesigner()
    : FileBundleTreeViewModel([
        new FileBundleDirectoryNode("Animals",
        [
            new FileBundleDirectoryNode("Mammals",
            [
                new FileBundleLeafNode("Lion",
                                       new CmbModelFileBundle(new FinFile(""))),
                new FileBundleLeafNode("Cat",
                                       new OggAudioFileBundle(new FinFile("")))
            ])
        ])
    ]);

// Node types
public abstract class BFileBundleNode(string text)
    : BViewModel, IFileTreeNode {
  public string Text => text;
  public IFileTreeParentNode? Parent { get; set; }
}

public sealed class FileBundleDirectoryNode
    : BFileBundleNode, IFileBundleNode, IFileTreeParentNode {
  private readonly IReadOnlyList<IFileBundleNode>? subNodes_;

  private ISynchronizedView<IFileBundleNode, IFileBundleNode>?
      filteredSubNodes_;
  private INotifyCollectionChangedSynchronizedViewList<IFileBundleNode>?
      filteredSubNodesViewList_;
  private IFilter<IFileBundle>? filter_;

  public FileBundleDirectoryNode(
      string label,
      IReadOnlyList<IFileBundleNode>? subNodes) : this(label,
    subNodes,
    new HashSet<string>([label])) { }

  public FileBundleDirectoryNode(
      string label,
      IReadOnlyList<IFileBundleNode>? subNodes,
      IReadOnlySet<string> filterTerms) : base(label) {
    this.subNodes_ = subNodes;
    if (this.subNodes_ != null) {
      foreach (var subNode in this.subNodes_) {
        if (subNode is BFileBundleNode bNode) {
          bNode.Parent = this;
        }
      }
    }

    this.Label = label;
    this.FilterTerms = filterTerms;
  }

  internal IReadOnlyList<IFileBundleNode>? SubNodes => this.subNodes_;
  internal bool HasMaterializedFilteredSubNodes => this.filteredSubNodes_ != null;

  public IFileBundle? Value => null;

  public bool HasChildren => this.subNodes_ is { Count: > 0 };

  public INotifyCollectionChangedSynchronizedViewList<IFileBundleNode>?
      FilteredSubNodes {
    get {
      if (this.subNodes_ == null) {
        return null;
      }

      if (this.filteredSubNodesViewList_ == null) {
        var obsList = new ObservableList<IFileBundleNode>(this.subNodes_);
        this.filteredSubNodes_ = obsList.CreateView(t => t);
        if (this.filter_ != null) {
          this.filteredSubNodes_.AttachFilter(n => n.InFilter);
        }

        this.filteredSubNodesViewList_ =
            this.filteredSubNodes_.ToNotifyCollectionChanged();
      }

      return this.filteredSubNodesViewList_;
    }
  }

  public MaterialIconKind? Icon => null;
  public string Label { get; }
  public IReadOnlySet<string> FilterTerms { get; }

  public IFilter<IFileBundle>? Filter {
    set {
      this.filter_ = value;
      if (this.subNodes_ == null) {
        this.InFilter = value == null;
        return;
      }

      var inFilter = false;
      foreach (var node in this.subNodes_) {
        node.Filter = value;
        inFilter |= node.InFilter;
      }

      this.InFilter = value == null || inFilter;

      if (this.filteredSubNodes_ != null) {
        if (value == null) {
          this.filteredSubNodes_.ResetFilter();
        } else {
          this.filteredSubNodes_.AttachFilter(n => n.InFilter);
        }
      }
    }
  }

  public bool InFilter { get; private set; } = true;

  public IEnumerable<IFileTreeNode> ChildNodes
    => this.subNodes_?.Cast<IFileTreeNode>() ?? [];
}

public sealed class FileBundleLeafNode(
    string label,
    IFileBundle data)
    : BFileBundleNode(label), IFileBundleNode, IFileTreeLeafNode {
  public INotifyCollectionChangedSynchronizedViewList<
      IFileBundleNode>? FilteredSubNodes => null;
  public bool HasChildren => false;

  public MaterialIconKind? Icon => data.Type switch {
      FileBundleType.AUDIO => MaterialIconKind.VolumeHigh,
      FileBundleType.IMAGE => MaterialIconKind.ImageOutline,
      FileBundleType.MODEL => MaterialIconKind.CubeOutline,
      FileBundleType.SCENE => MaterialIconKind.Web,
  };

  public IFileBundle Value => data;
  public IFileBundle File => data;
  public string Label => label;

  public IFilter<IFileBundle>? Filter {
    set => this.InFilter = value?.MatchesNode(this) ?? true;
  }

  public bool InFilter { get; private set; } = true;
}

public sealed class FileBundleFilter(IReadOnlySet<string> tokens)
    : IFilter<IFileBundle> {
  public static FileBundleFilter? FromText(string? text) {
    var tokens = text?.Split([' ', '\t', '\n'],
                             StringSplitOptions.RemoveEmptyEntries |
                             StringSplitOptions.TrimEntries);
    return tokens?.Length > 0
        ? new FileBundleFilter(new HashSet<string>(tokens))
        : null;
  }

  public bool MatchesNode(IFileBundleNode node) {
    var fileBundle = node.Value;
    if (fileBundle == null) {
      return false;
    }

    var label = node.Label;
    var displayFullPath = fileBundle.DisplayFullPath;
    var mainFile = fileBundle.MainFile;
    var mainMatchesBundlePath = mainFile != null &&
        displayFullPath.SequenceEqual(mainFile.DisplayFullPath);

    foreach (var token in tokens) {
      if (this.ContainsToken_(label, token) ||
          this.ContainsToken_(displayFullPath, token)) {
        continue;
      }

      if (mainFile != null &&
          !mainMatchesBundlePath &&
          this.ContainsToken_(mainFile.DisplayFullPath, token)) {
        continue;
      }

      var matchedExtraFile = false;
      foreach (var file in fileBundle.Files) {
        if (ReferenceEquals(file, mainFile)) {
          continue;
        }

        if (this.ContainsToken_(file.DisplayFullPath, token)) {
          matchedExtraFile = true;
          break;
        }
      }

      if (!matchedExtraFile) {
        return false;
      }
    }

    return true;
  }

  private bool ContainsToken_(ReadOnlySpan<char> text, ReadOnlySpan<char> token)
    => text.Contains(token, StringComparison.OrdinalIgnoreCase);
}