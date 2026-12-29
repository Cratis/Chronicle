// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Concepts.Sinks;

/// <summary>
/// Describes one external service a sink writes state to, and the operations it uses on it.
/// </summary>
/// <param name="Service">The <see cref="ExternalServiceName"/> of the registered external service.</param>
/// <param name="Upsert">The name of the operation on the service that creates or replaces an instance.</param>
/// <param name="Remove">The name of the operation that removes an instance; none means removals are refused.</param>
/// <param name="Read">The name of the operation that reads an instance back.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Sinks.ExternalServiceSinkTarget")]
public record ExternalServiceSinkTarget(
    [Id(0)] ExternalServiceName Service,
    [Id(1)] string Upsert,
    [Id(2)] string? Remove = null,
    [Id(3)] string? Read = null);
