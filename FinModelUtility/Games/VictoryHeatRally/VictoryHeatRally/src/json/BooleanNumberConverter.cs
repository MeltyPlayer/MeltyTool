using System.Globalization;

using Newtonsoft.Json;

namespace vhr.json;

/// <summary>
///   Coerces between JSON booleans (<c>true</c>/<c>false</c>) and numeric types
///   (<c>int</c>, <c>float</c>, and <c>bool</c>), since GameMaker exports mix
///   <c>true</c>/<c>false</c> and <c>1</c>/<c>0</c>.
/// </summary>
internal sealed class BooleanNumberConverter : JsonConverter {
  public override bool CanConvert(Type objectType) {
    var targetType = Nullable.GetUnderlyingType(objectType) ?? objectType;
    return targetType == typeof(bool) ||
           targetType == typeof(int) ||
           targetType == typeof(float);
  }

  public override object? ReadJson(
      JsonReader reader,
      Type objectType,
      object? existingValue,
      JsonSerializer serializer) {
    var underlyingType = Nullable.GetUnderlyingType(objectType);
    var targetType = underlyingType ?? objectType;

    if (reader.TokenType == JsonToken.Null) {
      return underlyingType != null
          ? null
          : Activator.CreateInstance(targetType);
    }

    if (targetType == typeof(bool)) {
      return reader.TokenType switch {
          JsonToken.Boolean => (bool) reader.Value!,
          JsonToken.Integer or JsonToken.Float =>
              Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture) != 0,
          JsonToken.String => ParseBoolString((string) reader.Value!),
          _ => throw new JsonSerializationException(
              $"Cannot convert {reader.TokenType} to bool."),
      };
    }

    if (targetType == typeof(int)) {
      return reader.TokenType switch {
          JsonToken.Boolean => (bool) reader.Value! ? 1 : 0,
          JsonToken.Integer or JsonToken.Float =>
              Convert.ToInt32(reader.Value, CultureInfo.InvariantCulture),
          JsonToken.String => ParseIntString((string) reader.Value!),
          _ => throw new JsonSerializationException(
              $"Cannot convert {reader.TokenType} to int."),
      };
    }

    if (targetType == typeof(float)) {
      return reader.TokenType switch {
          JsonToken.Boolean => (bool) reader.Value! ? 1f : 0f,
          JsonToken.Integer or JsonToken.Float =>
              Convert.ToSingle(reader.Value, CultureInfo.InvariantCulture),
          JsonToken.String => ParseFloatString((string) reader.Value!),
          _ => throw new JsonSerializationException(
              $"Cannot convert {reader.TokenType} to float."),
      };
    }

    throw new JsonSerializationException($"Unsupported target type {objectType}.");
  }

  public override bool CanWrite => false;

  public override void WriteJson(
      JsonWriter writer,
      object? value,
      JsonSerializer serializer)
    => throw new NotImplementedException();

  private static bool ParseBoolString(string value) {
    if (bool.TryParse(value, out var b)) {
      return b;
    }
    if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) {
      return d != 0;
    }
    throw new JsonSerializationException($"Cannot convert '{value}' to bool.");
  }

  private static int ParseIntString(string value) {
    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)) {
      return i;
    }
    if (bool.TryParse(value, out var b)) {
      return b ? 1 : 0;
    }
    throw new JsonSerializationException($"Cannot convert '{value}' to int.");
  }

  private static float ParseFloatString(string value) {
    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) {
      return f;
    }
    if (bool.TryParse(value, out var b)) {
      return b ? 1f : 0f;
    }
    throw new JsonSerializationException($"Cannot convert '{value}' to float.");
  }
}

