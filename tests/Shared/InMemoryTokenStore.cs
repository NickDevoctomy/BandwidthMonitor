using BandwidthMonitor.Core.Native;

namespace BandwidthMonitor.UnitTests.TestDoubles;

/// <summary>
/// A Credential Manager stand-in that keeps the token in memory.
/// </summary>
public sealed class InMemoryTokenStore : ITokenStore
{
    public InMemoryTokenStore(string? token = null)
    {
        Token = token;
    }

    public string? Token { get; set; }

    public string? Read() => Token;

    public void Write(string token) => Token = token;

    public void Delete() => Token = null;
}
