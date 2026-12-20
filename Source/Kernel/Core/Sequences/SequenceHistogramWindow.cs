// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// A histogram and its effective window for gRPC and Workbench callers.
/// </summary>
/// <param name="Buckets">The nonempty buckets in the effective window.</param>
/// <param name="EffectiveFrom">The inclusive start of the window that was searched.</param>
/// <param name="EffectiveTo">The exclusive end of the window that was searched.</param>
/// <param name="WasClamped">Whether the requested window was narrowed by the histogram budget.</param>
[ReadModel]
[BelongsTo(WellKnownServices.EventSequences)]
public record SequenceHistogramWindow(
    IEnumerable<SequenceHistogramBucket> Buckets,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset EffectiveTo,
    bool WasClamped)
{
    /// <summary>
    /// Gets the event sequence histogram and the effective time window it covers.
    /// </summary>
    /// <param name="storage">The event storage.</param>
    /// <param name="options">The kernel configuration.</param>
    /// <param name="timeProvider">The clock used for an omitted upper bound and the aggregation deadline.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="resolution">The time bucket size. Defaults to hour.</param>
    /// <param name="eventSourceId">Optional event source identifier.</param>
    /// <param name="eventSourceType">Optional event source type.</param>
    /// <param name="eventStreamType">Optional event stream type.</param>
    /// <param name="correlationId">Optional correlation identifier.</param>
    /// <param name="eventTypeIds">Optional comma separated event type identifiers.</param>
    /// <param name="tags">Optional comma separated tags.</param>
    /// <param name="occurredFrom">Optional inclusive occurred bound.</param>
    /// <param name="occurredTo">Optional exclusive occurred bound.</param>
    /// <returns>The histogram and its effective time window.</returns>
    /// <exception cref="TimeoutException">The histogram aggregation exceeded its time budget.</exception>
    public static Task<SequenceHistogramWindow> WindowedSequenceHistogram(
        IStorage storage,
        IOptions<ChronicleOptions> options,
        TimeProvider timeProvider,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        string? resolution = default,
        string? eventSourceId = default,
        string? eventSourceType = default,
        string? eventStreamType = default,
        string? correlationId = default,
        string? eventTypeIds = default,
        string? tags = default,
        DateTimeOffset? occurredFrom = default,
        DateTimeOffset? occurredTo = default)
    {
        var criteria = EventSequenceQueryCriteriaFactory.Create(new(
            eventSourceId,
            eventSourceType,
            eventStreamType,
            correlationId,
            eventTypeIds,
            tags,
            occurredFrom,
            occurredTo));

        return EventSequenceQuerying.Histogram(storage, eventStore, @namespace, eventSequenceId, SequenceHistogramBucket.ParseResolution(resolution), criteria, options.Value.Histograms, timeProvider);
    }

    /// <summary>
    /// Gets the event sequence histogram and its effective time window, with named tag filtering.
    /// </summary>
    /// <param name="storage">The event storage.</param>
    /// <param name="options">The kernel configuration.</param>
    /// <param name="timeProvider">The clock used for an omitted upper bound and the aggregation deadline.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="namedTags">Optional named tag criteria.</param>
    /// <param name="resolution">The time bucket size. Defaults to hour.</param>
    /// <param name="eventSourceId">Optional event source identifier.</param>
    /// <param name="eventSourceType">Optional event source type.</param>
    /// <param name="eventStreamType">Optional event stream type.</param>
    /// <param name="correlationId">Optional correlation identifier.</param>
    /// <param name="eventTypeIds">Optional comma separated event type identifiers.</param>
    /// <param name="tags">Optional comma separated legacy tags.</param>
    /// <param name="occurredFrom">Optional inclusive occurred bound.</param>
    /// <param name="occurredTo">Optional exclusive occurred bound.</param>
    /// <returns>The histogram and its effective time window.</returns>
    /// <exception cref="TimeoutException">The histogram aggregation exceeded its time budget.</exception>
    public static Task<SequenceHistogramWindow> WindowedSequenceHistogramWithNamedTags(
        IStorage storage,
        IOptions<ChronicleOptions> options,
        TimeProvider timeProvider,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        IEnumerable<NamedTagQueryCriterion>? namedTags = default,
        string? resolution = default,
        string? eventSourceId = default,
        string? eventSourceType = default,
        string? eventStreamType = default,
        string? correlationId = default,
        string? eventTypeIds = default,
        string? tags = default,
        DateTimeOffset? occurredFrom = default,
        DateTimeOffset? occurredTo = default)
    {
        var criteria = EventSequenceQueryCriteriaFactory.CreateWithNamedTags(
            new(
                eventSourceId,
                eventSourceType,
                eventStreamType,
                correlationId,
                eventTypeIds,
                tags,
                occurredFrom,
                occurredTo),
            namedTags);

        return EventSequenceQuerying.Histogram(storage, eventStore, @namespace, eventSequenceId, SequenceHistogramBucket.ParseResolution(resolution), criteria, options.Value.Histograms, timeProvider);
    }
}
