// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The pending key pair is no longer needed: the authority refused the request it was generated for, or it outlived its grace.
/// Installing an identity clears it as well.
/// </summary>
/// <param name="StagingId">The staging to clear.</param>
[EventType]
public record FederationPendingKeyCleared(string StagingId);
