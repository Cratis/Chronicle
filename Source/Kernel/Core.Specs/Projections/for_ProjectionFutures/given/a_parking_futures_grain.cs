// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.given;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.InMemory.EventSequences;
using Cratis.Chronicle.Storage.InMemory.Projections;
using Cratis.Chronicle.Storage.Projections;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.Core;
using Orleans.TestKit;
using KernelStorage = Cratis.Chronicle.Storage.IStorage;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.given;

public class a_parking_futures_grain : Specification
{
    protected const string Person = "fictional-person";
    protected const string Source = "fictional-source";
    protected static readonly EventSequenceId _currentSequence = "current-sequence";
    protected static readonly EventSequenceId _otherSequence = "other-sequence";
    protected static readonly ProjectionId _projectionId = FuturesTelemetry.Key.ProjectionId;
    protected static readonly SemanticVersion _belowTheFloor = ClusterReleaseBoundary.ProjectionFutureReferences;
    protected static readonly TimeSpan _reprobeInterval = TimeSpan.FromSeconds(30);
    protected readonly ProjectionFuturesStorage _persisted = new();
    protected readonly CapturingLogger<ProjectionFutures> _logger = new();
    protected readonly IEncryptionKeyStorage _keys = Substitute.For<IEncryptionKeyStorage>();
    protected readonly AdjustableClock _clock = new();
    protected Exception? _readFailure;
    protected EventSequenceNumber? _unreadable;
    protected Action? _onRead;
    protected TestKitSilo _silo;
    readonly FuturesTelemetry _telemetry = new();
    readonly Dictionary<(EventSequenceId, EventSequenceNumber), AppendedEvent> _events = [];
    readonly List<ulong> _reads = [];

    protected IEnumerable<ulong> SequenceNumbersRead => _reads;

    protected static ProjectionFuture Future(ulong sequenceNumber, double age = 0)
    {
        dynamic content = new ExpandoObject();
        content.name = Person;
        var context = EventContext.Empty with
        {
            SequenceNumber = sequenceNumber,
            EventType = new("child", 1),
            EventSourceId = Source,
            Subject = Person
        };
        return new(
            ProjectionFutureId.New(),
            _projectionId,
            new AppendedEvent(context, content),
            PropertyPath.Root,
            new PropertyPath("children"),
            new PropertyPath("id"),
            new PropertyPath("id"),
            new Key(Person, ArrayIndexers.NoIndexers),
            FuturesTelemetry.Now.AddSeconds(-age))
        {
            CanonicalParentKey = Person
        };
    }

    protected static ProjectionFuture WithContext(ProjectionFuture future, Func<EventContext, EventContext> change) =>
        future with { Event = future.Event with { Context = change(future.Event.Context) } };

    protected static ProjectionFuture Reference(ulong sequenceNumber, double age = 0, EventSequenceId? eventSequenceId = null) =>
        ProjectionFutureReference.From(Future(sequenceNumber, age), eventSequenceId ?? _currentSequence);

    protected static ProjectionFuture WithIdInOrder(ProjectionFuture future, int position) =>
        future with { Id = new Guid(position + 1, 0, 0, new byte[8]) };

    protected void Append(ProjectionFuture future, EventSequenceId? eventSequenceId = null) =>
        _events[(eventSequenceId ?? _currentSequence, future.Event.Context.SequenceNumber)] = future.Event;

    protected void Redact(
        ProjectionFuture future,
        EventSourceId? eventSourceId = null,
        EventTypeId? originalEventType = null,
        EventSequenceId? eventSequenceId = null)
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)[RedactionEventContent.OriginalEventTypeField] = (originalEventType ?? future.Event.Context.EventType.Id).Value;
        Redact(future, content, eventSourceId, eventSequenceId);
    }

    protected void RedactWithoutOriginalEventType(ProjectionFuture future) => Redact(future, new ExpandoObject());

    protected void Erase(EncryptionKeyIdentifier identifier, bool newKeyAllowed = false) =>
        _keys.GetErasureForRelease(FuturesTelemetry.Key.EventStore, FuturesTelemetry.Key.Namespace, identifier)
            .Returns(new EncryptionKeyErasure(1u, ["fingerprint"], newKeyAllowed));

    protected void FailErasureLookups(Exception failure) =>
        _keys.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .Returns(Task.FromException<EncryptionKeyErasure?>(failure));

    protected void FailErasureLookups(EncryptionKeyIdentifier identifier, Exception failure) =>
        _keys.GetErasureForRelease(FuturesTelemetry.Key.EventStore, FuturesTelemetry.Key.Namespace, identifier)
            .Returns(Task.FromException<EncryptionKeyErasure?>(failure));

    protected async Task<ProjectionFutures> Activate(
        bool? enabled = true,
        int cap = 1_000,
        int batchSize = 100,
        SemanticVersion? release = null,
        IProjectionFuturesStorage? persisted = null)
    {
        var key = FuturesTelemetry.Key;
        var kernelStorage = Substitute.For<KernelStorage>();
        var namespaceStorage = kernelStorage.GetEventStore(key.EventStore).GetNamespace(key.Namespace);
        namespaceStorage.ProjectionFutures.Returns(persisted ?? _persisted);
        foreach (var eventSequenceId in new[] { _currentSequence, _otherSequence })
        {
            var events = EventsOf(eventSequenceId);
            namespaceStorage.GetEventSequence(eventSequenceId).Returns(events);
        }

        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(release ?? ClusterReleaseBoundary.ProjectionFutureParking, 1)], 0, 0));

        var provider = new ProjectionFuturesStorageProvider(kernelStorage);
        var grainId = GrainId.Create("projection-futures", key.ToString());
        var loaded = new GrainState<ProjectionFuturesState>();
        await provider.ReadStateAsync("state", grainId, loaded);
        var state = Substitute.For<IStorage<ProjectionFuturesState>>();
        state.State = loaded.State;
        state.WriteStateAsync().Returns(_ => provider.WriteStateAsync("state", grainId, new GrainState<ProjectionFuturesState> { State = state.State }));

        var silo = _silo = new TestKitSilo();
        silo.Options.StorageFactory = _ => state;
        silo.AddService(_telemetry.Metrics);
        silo.AddService(kernelStorage);
        silo.AddService(releases);
        silo.AddService(_keys);
        silo.AddService<ILogger<ProjectionFutures>>(_logger);
        silo.AddService<TimeProvider>(_clock);
        silo.AddService(Options.Create(enabled is null
            ? new ChronicleOptions()
            : new ChronicleOptions
            {
                ReadModels = new() { Futures = new() { ParkingEnabled = enabled.Value, PendingCap = cap, ReadmitBatchSize = batchSize, ReprobeInterval = _reprobeInterval } }
            }));
        return await silo.CreateGrainAsync<ProjectionFutures>(key.ToString());
    }

    protected async Task<ParkedProjectionFuture[]> Parked() => (await _persisted.GetParked(_projectionId, 0, 1_000)).ToArray();

    protected async Task<ProjectionFuture[]> Pending() => (await _persisted.GetForProjection(_projectionId)).ToArray();

    protected async Task Park(params ProjectionFuture[] futures)
    {
        foreach (var future in futures)
        {
            await _persisted.Save(_projectionId, future);
            await _persisted.Park(_projectionId, future.Id, ParkReason.RetryFailedAfterAge, FuturesTelemetry.Now);
        }
    }

    protected string Logged() => string.Join('\n', _logger.Entries.SelectMany(entry => entry.State.Select(field => field.Value?.ToString()).Append(entry.Message).Append(entry.Exception?.ToString())));

    void Establish()
    {
        _keys.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .Returns((EncryptionKeyErasure?)null);
    }

    void Destroy() => _telemetry.Dispose();

    void Redact(ProjectionFuture future, ExpandoObject content, EventSourceId? eventSourceId = null, EventSequenceId? eventSequenceId = null)
    {
        var redaction = WithContext(future, context => context with
        {
            EventType = new(GlobalEventTypes.Redaction, 1),
            EventSourceId = eventSourceId ?? context.EventSourceId
        });
        Append(redaction with { Event = redaction.Event with { Content = content } }, eventSequenceId);
    }

    IEventSequenceStorage EventsOf(EventSequenceId eventSequenceId)
    {
        var storage = Substitute.For<IEventSequenceStorage>();
        storage.GetRange(
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSourceId?>(),
            Arg.Any<IEnumerable<EventType>?>(),
            Arg.Any<IEnumerable<Tag>?>(),
            Arg.Any<CancellationToken>())
            .Returns(call => Read(eventSequenceId, call.ArgAt<EventSequenceNumber>(0)));
        return storage;
    }

    Task<IEventCursor> Read(EventSequenceId eventSequenceId, EventSequenceNumber sequenceNumber)
    {
        _reads.Add(sequenceNumber.Value);
        _onRead?.Invoke();
        if (_readFailure is not null && (_unreadable is null || _unreadable == sequenceNumber))
        {
            return Task.FromException<IEventCursor>(_readFailure);
        }

        return Task.FromResult<IEventCursor>(new EventCursor(_events.TryGetValue((eventSequenceId, sequenceNumber), out var stored) ? [stored] : []));
    }
}
