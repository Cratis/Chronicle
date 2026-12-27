// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.given;

/// <summary>
/// A child projection with waiting futures in a futures grain that records what is reported to it. Futures the grain accepts are no longer pending.
/// </summary>
public class futures_that_can_be_parked : a_resolve_futures_step
{
    protected static readonly EventType _parentEventType = new("ParentEvent", EventTypeGeneration.First);
    protected static readonly EventType _unrelatedEventType = new("UnrelatedEvent", EventTypeGeneration.First);
    protected static readonly TimeSpan _parkAge = TimeSpan.FromHours(24);
    protected static readonly TimeSpan _reprobeInterval = TimeSpan.FromSeconds(30);
    protected readonly AdjustableClock _clock = new();
    protected readonly List<ProjectionFuture> _waiting = [];
    protected readonly List<(ProjectionFutureId Id, ParkReason Reason)> _reported = [];
    protected IClusterReleases _releases;
    protected Configuration.ProjectionFutures _parking;
    protected IProjection _child;
    protected bool _accepts = true;
    protected Func<AppendedEvent, KeyResolverResult> _resolveKey;
    protected Func<AppendedEvent?> _readEvent;

    void Establish()
    {
        _parking = ParkingWith(enabled: true);
        _resolveKey = @event => KeyResolverResult.Deferred(_waiting.First(future => future.Event.Context.SequenceNumber == @event.Context.SequenceNumber));
        _readEvent = () => null;
        _releases = Substitute.For<IClusterReleases>();
        RunTheClusterAt(ClusterReleaseBoundary.ProjectionFutureParking);

        _projectionFutures.GetFuturesWithReferences().Returns(_ => Task.FromResult<IEnumerable<ProjectionFuture>>(_waiting.ToArray()));
        _projectionFutures.ResolveFuture(Arg.Any<ProjectionFutureId>()).Returns(call =>
        {
            _waiting.RemoveAll(future => future.Id == call.Arg<ProjectionFutureId>());
            return Task.CompletedTask;
        });
        _projectionFutures.ReportRetryFailed(Arg.Any<ProjectionFutureId>(), EventSequenceId.Log)
            .Returns(call => Report(call.Arg<ProjectionFutureId>(), ParkReason.RetryFailedAfterAge));
        _projectionFutures.ReportNotApplicable(Arg.Any<ProjectionFutureId>(), Arg.Any<ParkReason>(), EventSequenceId.Log)
            .Returns(call => Report(call.Arg<ProjectionFutureId>(), call.Arg<ParkReason>()));

        _child = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _child.Parent.Returns(_projection);
        _child.HasParent.Returns(true);
        _child.Path.Returns(new ProjectionPath("children"));
        _child.ChildrenPropertyPath.Returns(new PropertyPath("children"));
        _child.IdentifiedByProperty.Returns(new PropertyPath("id"));
        _child.ChildProjections.Returns([]);
        _child.GetKeyResolverFor(_event.Context.EventType).Returns(Resolve);
        _projection.GenerationDelivery.Returns(EventGenerationDelivery.Pinned);
        _projection.OwnEventTypes.Returns([_parentEventType]);
        _projection.ChildProjections.Returns([_child]);
        _eventSequenceStorage.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>()).Returns(_ =>
        {
            var stored = _readEvent();
            IEnumerable<AppendedEvent> page = stored is null ? [] : [stored];
            var cursor = Substitute.For<IEventCursor>();
            cursor.Current.Returns(page);
            cursor.MoveNext().Returns(stored is not null, false);
            return cursor;
        });

        _tracker = new ProjectionFuturesTracker(_clock);
        CreateStep();

        Task<KeyResolverResult> Resolve(IEventSequenceStorage storage, ISink sink, AppendedEvent @event) => Task.FromResult(_resolveKey(@event));
    }

    protected static Configuration.ProjectionFutures ParkingWith(bool enabled, int batchSize = 100, int pendingCap = 1_000) => new()
    {
        ParkingEnabled = enabled,
        ParkAge = _parkAge,
        ReprobeInterval = _reprobeInterval,
        ReadmitBatchSize = batchSize,
        PendingCap = pendingCap
    };

    protected void CreateStep() =>
        _step = new ResolveFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _typeFormats, _objectComparer, _futureProtection, _logger, _eventSequenceStorage, _sink)
        {
            ClusterReleases = _releases,
            Parking = _parking
        };

    protected void RunTheClusterAt(Concepts.System.SemanticVersion release) =>
        _releases.Summarize().Returns(new ClusterReleaseSummary([(release, 1)], 0, 0));

    protected ProjectionFuture AddWaiting(EventSequenceNumber sequenceNumber, TimeSpan age, string childPath = "children")
    {
        var future = new ProjectionFuture(
            ProjectionFutureId.New(),
            _projection.Identifier,
            _event with { Context = _event.Context with { SequenceNumber = sequenceNumber } },
            PropertyPath.Root,
            new PropertyPath(childPath),
            new PropertyPath("id"),
            new PropertyPath("id"),
            new Key("parent-key", ArrayIndexers.NoIndexers),
            _clock.GetUtcNow() - age)
        { EventSequenceId = EventSequenceId.Log };
        _waiting.Add(future);
        return future;
    }

    protected ProjectionFuture AddWaitingReference(EventSequenceNumber sequenceNumber, EventSequenceId? eventSequenceId)
    {
        var future = AddWaiting(sequenceNumber, TimeSpan.Zero);
        _waiting.Remove(future);
        var reference = ProjectionFutureReference.From(future, EventSequenceId.Log) with { EventSequenceId = eventSequenceId };
        _waiting.Add(reference);
        return reference;
    }

    protected async Task Handle(EventType eventType, EventObservationState state = EventObservationState.None) =>
        await _step.Perform(_projection, ContextFor(eventType, state));

    protected async Task RetryDuringAReplay(EventType eventType) =>
        await _step.Perform(_projection, ContextFor(eventType) with { IsReplayRetry = true });

    protected KeyResolverResult ChildOf(string document) =>
        KeyResolverResult.Resolved(new Key(document, new ArrayIndexers([new ArrayIndexer(new PropertyPath("children"), new PropertyPath("id"), "child")])));

    protected ProjectionEventContext ContextFor(EventType eventType, EventObservationState state = EventObservationState.None)
    {
        var document = new ExpandoObject();
        ((IDictionary<string, object?>)document)[WellKnownProperties.ReadModelInstanceInitialized] = true;
        var @event = _event with { Context = _event.Context with { EventType = eventType, SequenceNumber = 100, ObservationState = state } };
        return new(
            new Key("another-document", ArrayIndexers.NoIndexers),
            @event,
            new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), @event, document),
            ProjectionOperationType.None,
            NeedsInitialState: false);
    }

    bool Report(ProjectionFutureId futureId, ParkReason reason)
    {
        _reported.Add((futureId, reason));
        if (_accepts)
        {
            _waiting.RemoveAll(future => future.Id == futureId);
        }

        return _accepts;
    }
}
