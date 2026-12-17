using fin.importers;

using readOnly;

namespace fin.model;

[GenerateReadOnly]
public partial interface IModel : IResource {
  new ISkeleton Skeleton { get; }
  new ISkin Skin { get; }
  new IMaterialManager MaterialManager { get; }
  new IAnimationManager AnimationManager { get; }
}