// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The pending key pair is no longer needed: the authority refused the request it was generated for, or it outlived its grace.
/// Installing an identity clears it as well.
/// </summary>
/// <remarks>
/// Not an event type: it is kept on this silo only and never written to the event log.
/// </remarks>
public record FederationPendingKeyCleared();
