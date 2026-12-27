// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Observation;

/// <summary>
/// Represents the filters to apply when an observer subscribes to an event sequence.
/// </summary>
/// <param name="Tags">Collection of tags used to filter which events are observed. Only events tagged with at least one of these tags are dispatched to the observer.</param>
/// <param name="EventSourceType">Optional <see cref="Events.EventSourceType"/> filter. When <see cref="EventSourceType.Unspecified"/>, all event source types are observed.</param>
/// <param name="EventStreamType">Optional <see cref="Events.EventStreamType"/> filter. When <see cref="EventStreamType.All"/>, all event stream types are observed.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Observation.ObserverFilters")]
public record ObserverFilters(
    [Id(0)] IEnumerable<string> Tags,
    [Id(1)] EventSourceType? EventSourceType = default,
    [Id(2)] EventStreamType? EventStreamType = default)
{
    /// <summary>
    /// Gets a default <see cref="ObserverFilters"/> that applies no filtering.
    /// </summary>
    public static readonly ObserverFilters None = new([]);

    /// <summary>
    /// Check whether the filters can exclude an event. Filters that name nothing let every event through.
    /// </summary>
    /// <returns>True when there is an event the filters exclude.</returns>
    public bool CanExcludeEvents() =>
        Tags.Any() ||
        (EventSourceType is not null && EventSourceType != Events.EventSourceType.Unspecified) ||
        EventStreamType is { IsAll: false };

    /// <summary>
    /// Check whether an appended event passes all observer filters.
    /// </summary>
    /// <param name="appendedEvent">The event to check.</param>
    /// <returns>True when the event passes the filters.</returns>
    public bool Matches(AppendedEvent appendedEvent) =>
        (EventSourceType is null || EventSourceType == Events.EventSourceType.Unspecified || appendedEvent.Context.EventSourceType == EventSourceType) &&
        (EventStreamType is not { IsAll: false } || appendedEvent.Context.EventStreamType == EventStreamType) &&
        (!Tags.Any() || Tags.Any(tag => appendedEvent.Context.Tags.Any(eventTag => eventTag.Value == tag)));
}
