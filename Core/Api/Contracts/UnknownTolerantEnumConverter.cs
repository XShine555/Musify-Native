using System.Text.Json;
using System.Text.Json.Serialization;

namespace Musify.Native.Core.Api.Contracts
{
    sealed class UnknownTolerantEnumConverter<TEnum> : JsonConverterFactory where TEnum : struct, Enum
    {
        readonly JsonStringEnumConverter<TEnum> _names = new JsonStringEnumConverter<TEnum>();

        public override bool CanConvert(Type typeToConvert) => _names.CanConvert(typeToConvert);

        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            if (_names.CreateConverter(typeToConvert, options) is JsonConverter<TEnum> known)
                return new Converter(known);

            throw new InvalidOperationException($"No enum converter is available for {typeToConvert.Name}.");
        }

        sealed class Converter(JsonConverter<TEnum> known) : JsonConverter<TEnum>
        {
            public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                try
                {
                    return known.Read(ref reader, typeToConvert, options);
                }
                catch (JsonException) when (reader.TokenType == JsonTokenType.String)
                {
                    return default;
                }
            }

            public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
                known.Write(writer, value, options);
        }
    }
}
