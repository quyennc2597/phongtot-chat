using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhongTot.Chat.Api.Json;

/// <summary>
/// Quyết định #20: enum trong JSON GHI ra dạng SỐ (khớp TINYINT, PROMPT); ĐỌC vào nhận cả số lẫn chuỗi
/// (tên enum, không phân biệt hoa thường) để client cũ / test gửi "text", "customer" vẫn chạy.
/// </summary>
public sealed class NumericEnumConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(NumericEnumConverter<>).MakeGenericType(typeToConvert))!;

    private sealed class NumericEnumConverter<T> : JsonConverter<T>
        where T : struct, Enum
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var number))
            {
                var value = (T)Enum.ToObject(typeof(T), number);
                return Enum.IsDefined(value) ? value : throw new JsonException($"Giá trị {number} không hợp lệ cho {typeof(T).Name}.");
            }

            if (reader.TokenType == JsonTokenType.String && EnumQuery.TryParse<T>(reader.GetString(), out var parsed))
            {
                return parsed;
            }

            throw new JsonException($"Giá trị không hợp lệ cho {typeof(T).Name}.");
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            writer.WriteNumberValue(Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture));
    }
}

/// <summary>C-02: enum trong query string — nhận số hoặc tên (không phân biệt hoa thường); giá trị phải được định nghĩa.</summary>
public static class EnumQuery
{
    public static bool TryParse<T>(string? raw, out T value)
        where T : struct, Enum
    {
        value = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var text = raw.Trim();
        if (text.Contains(',', StringComparison.Ordinal))
        {
            return false;
        }

        return Enum.TryParse(text, ignoreCase: true, out value) && Enum.IsDefined(value);
    }
}
