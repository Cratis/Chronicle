// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;
extern alias KernelCore;
using Cratis.Chronicle.Schemas;
using KernelConcepts::Cratis.Chronicle.Concepts.Events;
using KernelCore::Cratis.Chronicle.EventTypes;

namespace Cratis.Chronicle.Testing.EventSequences;

/// <summary>
/// Represents a minimal in-memory implementation of the kernel <see cref="IEventTypes"/> for in-process testing.
/// </summary>
/// <remarks>
/// This implementation returns an empty schema for all types, causing the <see cref="Json.ExpandoObjectConverter"/>
/// to fall back to generic conversion. It resolves only the kernel's own event types, such as the subscription
/// lifecycle events the kernel reads back from its committed history; application event types are not deserialized
/// in process.
/// </remarks>
internal sealed class InMemoryKernelEventTypes : IEventTypes
{
    static readonly Lazy<IReadOnlyDictionary<EventTypeId, Type>> _kernelEventTypes = new(() =>
        typeof(IEventTypes).Assembly.GetTypes()
            .Where(_ => Attribute.IsDefined(_, typeof(EventTypeAttribute)))
            .DistinctBy(_ => _.GetEventType().Id)
            .ToDictionary(_ => _.GetEventType().Id));

    /// <inheritdoc/>
    public JsonSchema GetJsonSchema(Type eventType) => new();

    /// <inheritdoc/>
    public Type GetClrTypeFor(EventTypeId eventTypeId) =>
        _kernelEventTypes.Value.TryGetValue(eventTypeId, out var type)
            ? type
            : throw new NotSupportedException($"Event type '{eventTypeId}' is not a kernel event type; in-process testing deserializes only kernel event types.");

    /// <inheritdoc/>
    public Task DiscoverAndRegister(KernelConcepts::Cratis.Chronicle.Concepts.EventStoreName eventStore) => Task.CompletedTask;
}
