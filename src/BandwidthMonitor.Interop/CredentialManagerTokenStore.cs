using System.Diagnostics.CodeAnalysis;
using BandwidthMonitor.Core.Native;
using Meziantou.Framework.Win32;

namespace BandwidthMonitor.Interop;

/// <summary>
/// <see cref="ITokenStore"/> over Windows Credential Manager, as a generic credential in the current account's store.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Thin Credential Manager adapter; exercised by running the app.")]
public sealed class CredentialManagerTokenStore : ITokenStore
{
    /// <summary>The credential's name, as shown in Credential Manager.</summary>
    public const string TargetName = "BandwidthMonitor:HomeAssistantToken";

    private const string UserName = "HomeAssistant";

    /// <inheritdoc />
    public string? Read() => CredentialManager.ReadCredential(TargetName)?.Password;

    /// <inheritdoc />
    public void Write(string token) =>
        CredentialManager.WriteCredential(TargetName, UserName, token, "Bandwidth Monitor: Home Assistant access token", CredentialPersistence.LocalMachine);

    /// <inheritdoc />
    public void Delete() => CredentialManager.TryDeleteCredential(TargetName);
}
