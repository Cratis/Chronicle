// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Monads;

namespace Cratis.Chronicle.Testing.Reactors;

/// <summary>
/// An <see cref="IReactorSideEffectHandlers"/> that records the side effects a reactor returns — events and commands
/// alike — instead of executing them when there are no explicit handlers. With explicit handlers it records outcomes
/// of <see cref="AppendBatches"/> handled by the built-in append handler.
/// </summary>
/// <param name="isClaimedReturnType">Checks whether a registered host handler claims a synchronous return type.</param>
/// <param name="explicitHandlers">The handlers to execute instead of just recording returned values, if supplied.</param>
sealed class RecordingReactorSideEffectHandlers(Func<Type, bool> isClaimedReturnType, IReactorSideEffectHandlers? explicitHandlers) : IReactorSideEffectHandlers
{
    readonly List<object> _produced = [];
    readonly List<ProducedEvent> _producedEvents = [];
    readonly List<AppendBatchOutcome> _appendBatchOutcomes = [];

    /// <summary>
    /// Gets the side effects the reactor produced, flattened — collections are expanded and
    /// <see cref="EventForEventSourceId"/> wrappers are unwrapped to the underlying event.
    /// </summary>
    public IReadOnlyList<object> Produced => _produced;

    /// <summary>
    /// Gets the produced events and their resolved destinations, excluding commands and other non-event side effects.
    /// </summary>
    public IReadOnlyList<ProducedEvent> ProducedEvents => _producedEvents;

    /// <summary>
    /// Gets the observed append batches in delivery and batch order.
    /// </summary>
    public IReadOnlyList<AppendBatchOutcome> AppendBatchOutcomes => _appendBatchOutcomes.AsReadOnly();

    /// <inheritdoc/>
    public bool CanHandle(ReactorContext reactorContext, object value)
    {
        if (reactorContext.EventStore is not null)
        {
            return CanHandle(reactorContext, reactorContext.EventStore, value);
        }

        return explicitHandlers?.CanHandle(reactorContext, value) ?? true;
    }

    /// <inheritdoc/>
    public bool CanHandle(ReactorContext reactorContext, IEventStore eventStore, object value) =>
        explicitHandlers?.CanHandle(reactorContext, eventStore, value) ?? true;

    /// <inheritdoc/>
    public bool CanHandleReturnType(Type type) => explicitHandlers?.CanHandleReturnType(type) ?? isClaimedReturnType(type);

    /// <inheritdoc/>
    Task<Result<ReactorSideEffectFailure>> IReactorSideEffectHandlers.Handle(ReactorContext reactorContext, IEventStore eventStore, object value)
    {
        if (explicitHandlers is not null)
        {
            var context = value is AppendBatches
                ? reactorContext with { AppendBatchCompleted = (index, batch, result) => RecordBatch(reactorContext, index, batch, result) }
                : reactorContext;
            return explicitHandlers.Handle(context, eventStore, value);
        }

        if (value is AppendBatches appendBatches)
        {
            RecordBatches(appendBatches, reactorContext, eventStore);
        }
        else
        {
            foreach (var item in Flatten(value))
            {
                Record(item, reactorContext, eventStore);
            }
        }

        return Task.FromResult(Result.Success<ReactorSideEffectFailure>());
    }

    static IEnumerable<object> Flatten(object value)
    {
        switch (value)
        {
            case EventsWithConcurrencyScopes eventsWithConcurrencyScopes:
                foreach (var @event in eventsWithConcurrencyScopes.Events)
                {
                    yield return @event;
                }

                break;

            case EventsWithDecisionReads eventsWithDecisionReads:
                foreach (var @event in eventsWithDecisionReads.Events)
                {
                    yield return @event;
                }

                break;

            case IEnumerable<object> collection:
                foreach (var item in collection)
                {
                    foreach (var inner in Flatten(item))
                    {
                        yield return inner;
                    }
                }

                break;

            default:
                yield return value;
                break;
        }
    }

    void RecordBatches(AppendBatches appendBatches, ReactorContext reactorContext, IEventStore eventStore)
    {
        for (var index = 0; index < appendBatches.Batches.Count; index++)
        {
            var batch = appendBatches.Batches[index];
            RecordBatch(reactorContext, index, batch, null);
            foreach (var item in batch)
            {
                Record(item, reactorContext, eventStore);
            }
        }
    }

    void RecordBatch(ReactorContext reactorContext, int index, IReadOnlyList<object> batch, AppendManyResult? result) =>
        _appendBatchOutcomes.Add(new(reactorContext.Delivery!, index, batch, result));

    void Record(object item, ReactorContext reactorContext, IEventStore eventStore)
    {
        var destination = item as EventForEventSourceId;
        var @event = destination?.Event ?? item;
        _produced.Add(@event);
        if (destination is null && !eventStore.EventTypes.HasFor(@event.GetType()))
        {
            return;
        }

        destination ??= new(reactorContext.GetEventSourceId(), @event)
        {
            EventSourceType = reactorContext.GetEventSourceType() ?? EventSourceType.Default,
            EventStreamType = reactorContext.GetEventStreamType() ?? EventStreamType.All,
            EventStreamId = reactorContext.GetEventStreamId() ?? EventStreamId.Default
        };
        var routing = destination.EventSource is null
            ? null
            : ResolvedEventRouting.Resolve(eventStore.EventSources, destination.EventSource, destination.EventStream, destination.EventSourceType, destination.EventStreamType);
        _producedEvents.Add(new(
            @event,
            destination.EventSourceId,
            routing?.SourceType ?? (string.IsNullOrEmpty(destination.EventSourceType.Value) ? EventSourceType.Default : destination.EventSourceType),
            routing?.StreamType ?? (string.IsNullOrEmpty(destination.EventStreamType.Value) ? EventStreamType.All : destination.EventStreamType),
            string.IsNullOrEmpty(destination.EventStreamId.Value) ? (EventStreamId)EventStreamId.Default : destination.EventStreamId));
    }
}
