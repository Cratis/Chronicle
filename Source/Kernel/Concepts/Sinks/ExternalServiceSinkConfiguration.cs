// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Concepts.Sinks;

/// <summary>
/// Describes a sink that stores a read model or reducer state in an external service, which is the storage.
/// </summary>
/// <param name="Service">The <see cref="ExternalServiceName"/> of the registered external service.</param>
/// <param name="Upsert">The name of the operation on the service that creates or replaces an instance.</param>
/// <param name="Remove">The name of the operation that removes an instance; none means removals are refused.</param>
/// <param name="Read">The name of the operation that reads an instance back; required for state that is read before it is changed.</param>
/// <param name="Replay">Whether the state can be replayed.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Sinks.ExternalServiceSinkConfiguration")]
public record ExternalServiceSinkConfiguration(
    [Id(0)] ExternalServiceName Service,
    [Id(1)] string Upsert,
    [Id(2)] string? Remove = null,
    [Id(3)] string? Read = null,
    [Id(4)] ExternalServiceReplay Replay = ExternalServiceReplay.Allowed)
{
    /// <summary>
    /// Gets a value indicating whether replaying is possible.
    /// </summary>
    public bool IsReplayable => Replay == ExternalServiceReplay.Allowed;
}
