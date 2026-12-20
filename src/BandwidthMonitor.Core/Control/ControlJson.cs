using System.Text.Json;
using System.Text.Json.Serialization;

namespace BandwidthMonitor.Core.Control;

/// <summary>
/// The JSON options both ends of the control pipe use.
/// </summary>
public sealed class ControlJson
{
    /// <summary>Gets the serializer options: web defaults, enums as names.</summary>
    public JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
