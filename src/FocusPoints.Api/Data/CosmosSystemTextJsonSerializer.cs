using System.Text.Json;
using Microsoft.Azure.Cosmos;

namespace FocusPoints.Api.Data;

/// <summary>Dokumenty w Cosmos DB mają ten sam format co kontrakt API (FocusJson).</summary>
public sealed class CosmosSystemTextJsonSerializer : CosmosSerializer
{
    public override T FromStream<T>(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using (stream)
        {
            if (typeof(Stream).IsAssignableFrom(typeof(T)))
            {
                return (T)(object)stream;
            }

            return JsonSerializer.Deserialize<T>(stream, ApiJson.Storage)!;
        }
    }

    public override Stream ToStream<T>(T input)
    {
        var stream = new MemoryStream();
        JsonSerializer.Serialize(stream, input, ApiJson.Storage);
        stream.Position = 0;
        return stream;
    }
}
