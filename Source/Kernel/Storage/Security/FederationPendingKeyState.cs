// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Chronicle.Storage.Security;

/// <summary>
/// The deletable state of a pending federation enrollment or renewal key.
/// </summary>
/// <param name="Reason">The purpose of the request.</param>
/// <param name="StagedAt">When the key was staged.</param>
/// <param name="StagingId">The identifier used to bind protection to this staging attempt.</param>
/// <param name="ProtectedPrivateKey">The wrapped private key, excluded from JSON diagnostics.</param>
/// <param name="IdentitySerial">The installed identity serial, or null before the first enrollment.</param>
/// <param name="OperationId">The operation holding the lease, or null when released.</param>
/// <param name="LeaseUntil">When another operation may take over.</param>
[GenerateSerializer, Alias("Cratis.Chronicle.Storage.Security.FederationPendingKeyState")]
public sealed record FederationPendingKeyState(
    [property: Id(0)] string Reason,
    [property: Id(1)] DateTimeOffset StagedAt,
    [property: Id(2)] string StagingId,
    [property: Id(3), JsonIgnore] string ProtectedPrivateKey,
    [property: Id(4)] string? IdentitySerial,
    [property: Id(5)] string? OperationId = null,
    [property: Id(6)] DateTimeOffset? LeaseUntil = null)
{
    /// <summary>
    /// Initializes an empty state for Orleans. It is not written to storage.
    /// </summary>
    public FederationPendingKeyState() : this(string.Empty, default, string.Empty, string.Empty, null)
    {
    }

    /// <inheritdoc/>
    public override string ToString() => nameof(FederationPendingKeyState);
}
