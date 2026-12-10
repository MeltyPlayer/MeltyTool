using schema.binary;

namespace fin.schema.data;

public interface IReadOnlySizedSection<out T> : IBinaryDeserializable
    where T : IBinaryDeserializable {
  T Data { get; }

  int TweakReadSize { get; set; }
}

public interface ISizedSection<out T>
    : IReadOnlySizedSection<T>, IBinaryConvertible
    where T : IBinaryConvertible;