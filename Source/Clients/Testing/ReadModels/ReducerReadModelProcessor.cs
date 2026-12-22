// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reducers;
using Cratis.Execution;

namespace Cratis.Chronicle.Testing.ReadModels;

/// <summary>
/// Processes events through a reducer to produce a read model instance for testing.
/// </summary>
internal static class ReducerReadModelProcessor
{
    /// <summary>
    /// Gets a value indicating whether this processor runs Chronicle's compliance and security stack.
    /// </summary>
    /// <remarks>
    /// A deployed Chronicle encrypts a reduced read model's <c language="csharp">[PII]</c> and <c language="csharp">[Encrypted]</c> members
    /// on the way into the sink and releases them on the way out. Nothing below does either — the reducer's own
    /// result is what a spec reads. Wire compliance and security in and flip this, and <see cref="SubstitutedLayers"/>
    /// stops reporting <see cref="ReadModelSubstitutedLayer.Compliance"/>.
    /// </remarks>
    public static bool AppliesCompliance => false;

    /// <summary>
    /// Processes the given events through the reducer for <typeparamref name="TReadModel"/> and returns the resulting read model.
    /// </summary>
    /// <typeparam name="TReadModel">Type of read model produced by the reducer.</typeparam>
    /// <param name="reducerType">The registered classic or self-reducer declaration.</param>
    /// <param name="events">The events to process.</param>
    /// <param name="context">The storage, artifacts, services and original event contexts for the fold.</param>
    /// <param name="initialState">Optional initial read model state the reducer reduces on top of.</param>
    /// <param name="eventPositions">Optional collection-wide positions for bare events grouped by key.</param>
    /// <returns>The reduced read model and the distinct event sources that passed the reducer's filters.</returns>
    /// <exception cref="ReducerFailed">Thrown when the reducer raises an error while processing the events.</exception>
    /// <exception cref="ReducerDeferred">Thrown when a batch reducer defers the event source.</exception>
    public static async Task<(TReadModel? State, IReadOnlyList<EventSourceId> EventSourceIds)> Process<TReadModel>(
        Type reducerType,
        IEnumerable<EventForEventSourceId> events,
        ReadModelFoldContext context,
        TReadModel? initialState = null,
        IReadOnlyList<int>? eventPositions = null)
        where TReadModel : class
    {
        var readModelType = context.ReadModelType;
        var eventStore = context.EventStore;
        var eventTypes = context.EventTypes;
        var eventContexts = context.EventContexts;
        var handler = eventStore.Reducers.GetHandlerForReadModelType(readModelType);
        var invoker = handler.Invoker;

        var eventsList = events.ToList();
        var contexts = eventContexts ?? eventsList.Select((@event, index) =>
        {
            return EventContext.From(
                eventStore.Name,
                eventStore.Namespace,
                eventTypes.GetEventTypeFor(@event.Event.GetType()),
                @event.EventSourceType,
                @event.EventSourceId,
                @event.EventStreamType,
                @event.EventStreamId,
                (EventSequenceNumber)(ulong)(eventPositions?[index] ?? index),
                CorrelationId.NotSet) with
            {
                Tags = @event.Event.GetType().GetTags().Concat(@event.Tags).Distinct(StringComparer.Ordinal).Select(tag => new Tag(tag)).ToArray()
            };
        }).ToArray();
        var (prepared, _) = await ReadModelEvents.Prepare(
            eventStore,
            eventsList.Select(input => (input.EventSourceId, input.Event)).ToArray(),
            contexts,
            persist: eventContexts is null || context.InputSequenceId is not null,
            inputSequenceId: context.InputSequenceId);
        var filters = new ObserverRouteFilter(reducerType, eventStore.EventSources, includeTagFilters: true);
        var eventsAndContexts = new List<EventAndContext>();
        foreach (var index in Enumerable.Range(0, prepared.Length).Where(index => filters.MatchesClient(contexts[index])))
        {
            var delivered = prepared[index];
            var type = new EventType(new(delivered.Context.EventType.Id.Value), new(delivered.Context.EventType.Generation.Value));
            var json = JsonSerializer.SerializeToNode(delivered.Content)!.AsObject();
            var content = await eventStore.EventSerializer.Deserialize(eventTypes.GetClrTypeFor(type.Id, type.Generation), json);
            eventsAndContexts.Add(new(content, contexts[index] with { EventType = type }));
        }

        var result = invoker is IBatchReducerInvoker batchInvoker
            ? await batchInvoker.Invoke(context.ServiceProvider, eventsAndContexts, initialState, PageContextFor(handler, eventStore.Name, eventStore.Namespace, eventsAndContexts))
            : await invoker.Invoke(context.ServiceProvider, eventsAndContexts, initialState);

        return (GetState<TReadModel>(result, readModelType), eventsAndContexts.Select(e => e.Context.EventSourceId).Distinct().ToArray());
    }

    /// <summary>
    /// Reduces typed input directly, without round-tripping event content through storage.
    /// </summary>
    /// <typeparam name="TReadModel">The reducer state type.</typeparam>
    /// <param name="invoker">The client dispatch adapter.</param>
    /// <param name="services">The reducer's activation services.</param>
    /// <param name="events">The ordered events with their synthetic contexts.</param>
    /// <param name="initial">The starting state.</param>
    /// <returns>The final state, or null if deleted.</returns>
    internal static async Task<TReadModel?> Process<TReadModel>(IReducerInvoker invoker, IServiceProvider services, IEnumerable<EventAndContext> events, TReadModel? initial)
        where TReadModel : class => GetState<TReadModel>(await invoker.Invoke(services, events, initial), typeof(TReadModel));

    static TReadModel? GetState<TReadModel>(ReduceResult result, Type readModelType)
        where TReadModel : class
    {
        // A batch reducer that deferred the event source writes no state; the kernel would deliver the events again later.
        if (result.RetryAfter is { } retryAfter)
        {
            throw new ReducerDeferred(readModelType, retryAfter);
        }

        // A reducer that raised an error must not surface its partial state as a successful projection —
        // the real reducer pipeline discards the result and pauses the partition. Fail loud instead so the
        // reducer bug is visible in the spec rather than masquerading as a (wrong) read model.
        if (!result.IsSuccess)
        {
            throw new ReducerFailed(readModelType, result.ErrorMessages, result.StackTrace);
        }

        return result.ReadModelState as TReadModel;
    }

    static BatchContext PageContextFor(IReducerHandler handler, EventStoreName eventStore, EventStoreNamespaceName @namespace, List<EventAndContext> events) => new(
        new ObserverId(handler.Id.Value),
        eventStore,
        @namespace,
        handler.EventSequenceId,
        ObservationOrigin.Live,
        [.. events.Select(_ => _.Context.EventSourceId).Distinct()],
        events.Count,
        events.Count > 0 ? events[0].Context.SequenceNumber : EventSequenceNumber.Unavailable,
        events.Count > 0 ? events[^1].Context.SequenceNumber : EventSequenceNumber.Unavailable,
        null,
        CancellationToken.None);
}
