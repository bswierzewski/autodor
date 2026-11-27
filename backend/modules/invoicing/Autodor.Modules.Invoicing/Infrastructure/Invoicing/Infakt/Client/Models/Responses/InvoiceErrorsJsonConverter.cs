using System.Text.Json;
using System.Text.Json.Serialization;

namespace Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Responses;

/// <summary>
/// Reads the variants of InFakt invoice errors: field errors, where each field holds a list or a single message,
/// or a plain message returned for unexpected errors.
/// </summary>
public class InvoiceErrorsJsonConverter : JsonConverter<Dictionary<string, string[]>>
{
    private const string GeneralErrorKey = "base";

    public override Dictionary<string, string[]> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var errors = document.RootElement;

        return errors.ValueKind switch
        {
            JsonValueKind.String => new() { [GeneralErrorKey] = ReadMessages(errors) },
            JsonValueKind.Object => errors.EnumerateObject()
                .ToDictionary(field => field.Name, field => ReadMessages(field.Value)),
            _ => throw new JsonException($"Unsupported InFakt invoice errors format: {errors.ValueKind}.")
        };
    }

    public override void Write(
        Utf8JsonWriter writer,
        Dictionary<string, string[]> value,
        JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, options);

    private static string[] ReadMessages(JsonElement element) =>
        element.ValueKind == JsonValueKind.Array
            ? [.. element.EnumerateArray().Select(message => message.ToString())]
            : [element.ToString()];
}
