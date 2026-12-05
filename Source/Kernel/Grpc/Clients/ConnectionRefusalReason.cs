// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Services.Clients;

/// <summary>
/// The reasons a connect handshake or keep-alive is refused.
/// </summary>
internal enum ConnectionRefusalReason
{
    /// <summary>The caller has neither a subject nor a client identifier.</summary>
    UnidentifiedCaller = 0,

    /// <summary>The connection is registered on another silo.</summary>
    RegisteredOnAnotherSilo = 1,

    /// <summary>The cluster-wide reservation is held by another owner.</summary>
    ReservedByAnotherCaller = 2,

    /// <summary>The local claim on the connection is held by another owner.</summary>
    ClaimedByAnotherCaller = 3,

    /// <summary>The handshake or keep-alive carries no connection identifier.</summary>
    MissingConnectionId = 4,

    /// <summary>The reservation is not held by the caller: released, expired, never reserved or held by another owner.</summary>
    NotReservedForCaller = 5,

    /// <summary>The reservation could not be verified across the cluster.</summary>
    OwnershipUnverifiable = 6
}
