using System.Text.Json;

namespace BandwidthMonitor.Core.SpeedTest;

/// <summary>
/// Default <see cref="ISpeedTestOutputParser"/>. The CLI writes one JSON object per line.
/// </summary>
public sealed class SpeedTestOutputParser : ISpeedTestOutputParser
{
    private const double BitsPerByte = 8;
    private const double BitsPerMegabit = 1_000_000;

    /// <inheritdoc />
    public SpeedTestResult? ParseResult(string output, DateTimeOffset started)
    {
        ArgumentNullException.ThrowIfNull(output);

        foreach (var root in JsonLines(output))
        {
            using (root)
            {
                var element = root.RootElement;
                if (GetString(element, "type") != "result")
                {
                    continue;
                }

                // bandwidth is bytes per second; Ookla's Mbps are megabits (10^6 bits) per second.
                var download = GetBandwidth(element, "download");
                var upload = GetBandwidth(element, "upload");
                if (download is null || upload is null)
                {
                    continue;
                }

                return new SpeedTestResult(
                    started,
                    Math.Round(download.Value * BitsPerByte / BitsPerMegabit, 2),
                    Math.Round(upload.Value * BitsPerByte / BitsPerMegabit, 2),
                    GetNumber(element, "ping", "latency"),
                    element.TryGetProperty("server", out var server) ? GetString(server, "name") : null);
            }
        }

        return null;
    }

    /// <inheritdoc />
    public string? FindError(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        foreach (var root in JsonLines(output))
        {
            using (root)
            {
                if (GetString(root.RootElement, "level") == "error" && GetString(root.RootElement, "message") is { } message)
                {
                    return message;
                }
            }
        }

        return null;
    }

    private static IEnumerable<JsonDocument> JsonLines(string output)
    {
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!line.StartsWith('{'))
            {
                continue;
            }

            // A line starting with '{' that parses is always a JSON object.
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(line);
            }
            catch (JsonException)
            {
                continue;
            }

            yield return document;
        }
    }

    private static double? GetBandwidth(JsonElement element, string direction) => GetNumber(element, direction, "bandwidth");

    private static double? GetNumber(JsonElement element, string section, string name) =>
        element.TryGetProperty(section, out var child) && child.ValueKind == JsonValueKind.Object &&
        child.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetDouble()
            : null;

    private static string? GetString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
