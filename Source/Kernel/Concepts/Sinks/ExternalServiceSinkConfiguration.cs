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
/// <param name="Replay">Whether the state can be replayed. It can only narrow what the write operations allow; when not stated it is derived from them.</param>
/// <param name="Then">Further services the same state is written to, in this order after the first. A removal goes the other way: the last service first, so a resource that depends on another is gone before what it depends on.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Sinks.ExternalServiceSinkConfiguration")]
public record ExternalServiceSinkConfiguration(
    [Id(0)] ExternalServiceName Service,
    [Id(1)] string Upsert,
    [Id(2)] string? Remove = null,
    [Id(3)] string? Read = null,
    [Id(4)] ExternalServiceReplay Replay = ExternalServiceReplay.Derived,
    [Id(5)] IReadOnlyList<ExternalServiceSinkTarget>? Then = null)
{
    /// <summary>
    /// Gets the targets the state is written to, in the order they are written: the first service, then the ones declared after it.
    /// Removals use the reverse order.
    /// </summary>
    public IReadOnlyList<ExternalServiceSinkTarget> Targets => [new(Service, Upsert, Remove, Read), .. Then ?? []];

    /// <summary>
    /// Gets a value indicating whether replaying is stated as allowed. <see cref="ExternalServiceReplay.Derived"/> is not known
    /// until the operations of the services are, so it is not replayable here; see <see cref="IsReplayableAgainst"/>.
    /// </summary>
    public bool IsReplayable => Replay == ExternalServiceReplay.Allowed;

    /// <summary>
    /// Gets whether replaying is possible, resolving <see cref="ExternalServiceReplay.Derived"/> against the services the sink writes to.
    /// A stated policy only narrows what the operations allow: <see cref="ExternalServiceReplay.None"/> always means no replay.
    /// </summary>
    /// <param name="services">The registered services, which must include every service the sink names.</param>
    /// <returns>True when the state can be replayed.</returns>
    public bool IsReplayableAgainst(IEnumerable<ExternalServiceDefinition> services) =>
        Replay switch
        {
            ExternalServiceReplay.None => false,
            ExternalServiceReplay.Allowed => true,
            _ => NonIdempotentWrites(services).Count == 0
        };

    /// <summary>
    /// Gets the write operations the sink uses that are not idempotent.
    /// </summary>
    /// <param name="services">The registered services.</param>
    /// <returns>The service and operation name of each write operation that is not idempotent; a service or operation that is not found is not listed.</returns>
    public IReadOnlyList<(ExternalServiceName Service, string Operation)> NonIdempotentWrites(IEnumerable<ExternalServiceDefinition> services)
    {
        var offending = new List<(ExternalServiceName, string)>();
        foreach (var target in Targets)
        {
            var service = services.FirstOrDefault(_ => _.Name == target.Service);
            if (service?.Endpoint.Writes is not { } writes) continue;
            foreach (var name in new[] { target.Upsert, target.Remove }.Where(_ => !string.IsNullOrWhiteSpace(_)))
            {
                if (writes.Operations.TryGetValue(name!, out var operation) && !operation.IsIdempotent(service.Endpoint.Type)) offending.Add((target.Service, name!));
            }
        }

        return offending;
    }

    /// <inheritdoc/>
    public virtual bool Equals(ExternalServiceSinkConfiguration? other) =>
        other is not null &&
        Service == other.Service &&
        Upsert == other.Upsert &&
        Remove == other.Remove &&
        Read == other.Read &&
        Replay == other.Replay &&
        (Then ?? []).SequenceEqual(other.Then ?? []);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.Add(Service);
        hash.Add(Upsert);
        hash.Add(Remove);
        hash.Add(Read);
        hash.Add(Replay);
        foreach (var target in Then ?? []) hash.Add(target);
        return hash.ToHashCode();
    }
}
