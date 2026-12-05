// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Clients;

namespace Cratis.Chronicle.Services.Clients;

/// <summary>
/// Extension methods for <see cref="ConnectionRefusalReason"/>.
/// </summary>
internal static class ConnectionRefusalReasonExtensions
{
    /// <summary>
    /// Determines why a keep-alive was denied access to its connection.
    /// </summary>
    /// <param name="connectionId">The connection identifier of the keep-alive.</param>
    /// <param name="owner">The caller.</param>
    /// <returns>The <see cref="ConnectionRefusalReason"/>.</returns>
    internal static ConnectionRefusalReason ForDeniedKeepAlive(string connectionId, ConnectionOwner owner)
    {
        if (string.IsNullOrEmpty(connectionId)) return ConnectionRefusalReason.MissingConnectionId;
        return owner.IsUnidentified ? ConnectionRefusalReason.UnidentifiedCaller : ConnectionRefusalReason.NotReservedForCaller;
    }

    /// <summary>
    /// Gets the stable value that names the reason in the log.
    /// </summary>
    /// <param name="reason">The <see cref="ConnectionRefusalReason"/>.</param>
    /// <returns>The log value.</returns>
    internal static string ToLogValue(this ConnectionRefusalReason reason) => reason switch
    {
        ConnectionRefusalReason.UnidentifiedCaller => "unidentified_caller",
        ConnectionRefusalReason.RegisteredOnAnotherSilo => "registered_on_another_silo",
        ConnectionRefusalReason.ReservedByAnotherCaller => "reserved_by_another_caller",
        ConnectionRefusalReason.ClaimedByAnotherCaller => "claimed_by_another_caller",
        ConnectionRefusalReason.MissingConnectionId => "missing_connection_id",
        ConnectionRefusalReason.NotReservedForCaller => "not_reserved_for_caller",
        ConnectionRefusalReason.OwnershipUnverifiable => "ownership_unverifiable",
        _ => "unknown"
    };
}
