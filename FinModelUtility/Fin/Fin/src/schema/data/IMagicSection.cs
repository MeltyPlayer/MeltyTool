using schema.binary;

namespace fin.schema.data;

public interface IReadOnlyMagicSection<T>
    : IReadOnlyMagicSection<string, T>
    where T : IBinaryDeserializable;

public interface IReadOnlyMagicSection<out TMagic, TData>
    : IReadOnlySizedSection<TData>
    where TData : IBinaryDeserializable {
  TMagic Magic { get; }
}

public interface IMagicSection<T> : IMagicSection<string, T>
    where T : IBinaryConvertible;

public interface IMagicSection<out TMagic, TData>
    : IReadOnlyMagicSection<TMagic, TData>, ISizedSection<TData>
    where TData : IBinaryConvertible;