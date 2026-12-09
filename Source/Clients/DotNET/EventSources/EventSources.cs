// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Reflection;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.EventSources;
using Cratis.Chronicle.Registrations;

namespace Cratis.Chronicle.EventSources;

/// <summary>
/// Represents an implementation of <see cref="IEventSources"/>.
/// </summary>
/// <param name="eventStore">The <see cref="IEventStore"/> the event sources belong to. Can be null for discovery only, in which case <see cref="Register"/> is not possible.</param>
/// <param name="clientArtifacts">The <see cref="IClientArtifactsProvider"/> providing the event source types.</param>
public class EventSources(IEventStore? eventStore, IClientArtifactsProvider clientArtifacts) : IEventSources
{
    FrozenDictionary<Type, EventSourceDefinition> _byType = FrozenDictionary<Type, EventSourceDefinition>.Empty;
    FrozenDictionary<string, EventSourceDefinition> _byName = FrozenDictionary<string, EventSourceDefinition>.Empty;

    /// <inheritdoc/>
    public IReadOnlyList<EventSourceDefinition> All => [.. _byType.Values];

    /// <inheritdoc/>
    public Task Discover()
    {
        var catalog = ExplicitArtifactCatalog.From(clientArtifacts);
        var definitions = clientArtifacts.EventSources.Select(type => Describe(type, catalog?.GetEventSourceNameFor(type))).ToArray();

        var duplicate = definitions
            .GroupBy(_ => _.Name, StringComparer.Ordinal)
            .FirstOrDefault(_ => _.Count() > 1);
        if (duplicate is not null)
        {
            throw new DuplicateEventSourceName(duplicate.Key, duplicate.Select(_ => _.ClrType));
        }

        AdoptDiscovery(new(definitions.ToFrozenDictionary(_ => _.ClrType), definitions.ToFrozenDictionary(_ => _.Name, StringComparer.Ordinal)));
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task Register()
    {
        if (PrepareRegistration() is { } request)
        {
            await RegisterPrepared(request);
        }
    }

    /// <inheritdoc/>
    public EventSourceDefinition GetFor(Type type) =>
        _byType.TryGetValue(type, out var definition) ? definition : throw new UnknownEventSource(type.FullName ?? type.Name);

    /// <inheritdoc/>
    public EventSourceDefinition GetFor(string name) =>
        _byName.TryGetValue(name, out var definition) ? definition : throw new UnknownEventSource(name);

    /// <summary>
    /// Describes the definition carried by a type.
    /// </summary>
    /// <param name="type">The type carrying the definition.</param>
    /// <returns>The <see cref="EventSourceDefinition"/>.</returns>
    /// <exception cref="DuplicateEventStreamName">The type declares the same stream twice.</exception>
    internal static EventSourceDefinition Describe(Type type) => Describe(type, null);

    /// <summary>
    /// Builds the event-source payload before registration effects.
    /// </summary>
    /// <returns>The prepared payload, or null when no sources were discovered.</returns>
    /// <exception cref="InvalidOperationException">The sources do not belong to an event store.</exception>
    internal RegisterEventSourcesRequest? PrepareRegistration()
    {
        if (_byType.Count == 0)
        {
            return null;
        }

        if (eventStore is null)
        {
            throw new InvalidOperationException("Event sources can only be registered when they belong to an event store.");
        }

        return new RegisterEventSourcesRequest
        {
            EventStore = eventStore.Name.Value,
            Sources = [.. All.Select(_ => _.ToContract())]
        };
    }

    /// <summary>
    /// Sends a prepared event-source registration payload.
    /// </summary>
    /// <param name="request">The prepared payload.</param>
    /// <returns>The wire registration operation.</returns>
    /// <exception cref="InvalidOperationException">The sources do not belong to an event store.</exception>
    internal Task RegisterPrepared(RegisterEventSourcesRequest request)
    {
        if (eventStore is null)
        {
            throw new InvalidOperationException("Event sources can only be registered when they belong to an event store.");
        }

        var servicesAccessor = (IChronicleServicesAccessor)eventStore.Connection;
        return servicesAccessor.Services.EventSources.RegisterEventSources(request).EnsureSuccess();
    }

    /// <summary>
    /// Captures immutable lookups suitable for sharing between testing stores.
    /// </summary>
    /// <returns>The discovered lookups with immutable stream lists.</returns>
    internal Discovery CaptureDiscovery()
    {
        var definitions = _byType.Values.Select(definition => definition with { Streams = definition.Streams.ToImmutableArray() }).ToArray();
        return new(definitions.ToFrozenDictionary(_ => _.ClrType), definitions.ToFrozenDictionary(_ => _.Name, StringComparer.Ordinal));
    }

    /// <summary>
    /// Adopts the discovery independently of the owning store and registration state.
    /// </summary>
    /// <param name="discovery">The discovered lookups.</param>
    internal void AdoptDiscovery(Discovery discovery) => (_byType, _byName) = discovery;

    static EventSourceDefinition Describe(Type type, string? registeredName)
    {
        var attribute = type.GetCustomAttribute<EventSourceAttribute>();
        var name = registeredName ?? ArtifactIdentity.EventSourceNameFor(type);
        var streams = type.GetCustomAttributes<EventStreamAttribute>()
            .Select(_ => new EventStream(_.Name, _.Description, _.Concurrency))
            .ToArray();

        var duplicateStream = streams.GroupBy(_ => _.Name, StringComparer.Ordinal).FirstOrDefault(_ => _.Count() > 1);
        if (duplicateStream is not null)
        {
            throw new DuplicateEventStreamName(type, duplicateStream.Key);
        }

        return new EventSourceDefinition(type, name, attribute?.Description ?? string.Empty, attribute?.Concurrency ?? ConcurrencyDimensions.None, streams);
    }

    /// <summary>
    /// The immutable event source lookups.
    /// </summary>
    /// <param name="ByType">Definitions by CLR type.</param>
    /// <param name="ByName">Definitions by event source name.</param>
    internal sealed record Discovery(FrozenDictionary<Type, EventSourceDefinition> ByType, FrozenDictionary<string, EventSourceDefinition> ByName);
}
