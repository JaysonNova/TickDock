using System.Text.Json;

// The shared feeds use the net48 serializer's object[] / dictionary contract.
namespace System.Web.Script.Serialization;

internal sealed class JavaScriptSerializer
{
    static readonly JsonSerializerOptions Options = new() { IncludeFields = true };
    public string Serialize(object value) => JsonSerializer.Serialize(value, Options);
    public T Deserialize<T>(string text) => JsonSerializer.Deserialize<T>(text, Options);
    public object DeserializeObject(string text)
    {
        using var doc = JsonDocument.Parse(text);
        return Read(doc.RootElement);
    }

    static object Read(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Array => value.EnumerateArray().Select(Read).ToArray(),
        JsonValueKind.Object => value.EnumerateObject().ToDictionary(x => x.Name, x => Read(x.Value)),
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.TryGetInt64(out long number) ? number :
            (object)value.GetRawText(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null
    };
}
