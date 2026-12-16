// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.given;
using Cratis.Chronicle.Observation.ObserverRouting;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Metrics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_running_the_safety_net;

public class given_stored_observer_progress : given.a_queue_with_an_unsubscribed_instance
{
    protected static readonly TimeSpan _reportAfter = TimeSpan.FromMinutes(30);
    protected readonly RecordingQueueLogger _logs = new();
    protected readonly Dictionary<ObserverId, ObserverState> _states = [];

    protected override ILogger<AppendedEventsQueue> Logger => _logs;

    protected IEnumerable<IReadOnlyDictionary<string, object?>> Warnings =>
        _logs.StructuredMessages(LogLevel.Warning, "ObserverStuckBehind");

    protected ObserverState StoreState(ObserverId id) => _states[id] = new()
    {
        Identifier = id,
        Owner = _eventSequence,
        RunningState = ObserverRunningState.Active,
        NextEventSequenceNumber = 5,
        DurableSubscription = new(ObserverSubscriptionKind.Projection, false, null, [])
    };

    protected async Task SetStuckBehindAfter(TimeSpan threshold, bool repairStuckProjectionSubscriptions = false)
    {
        var routing = Substitute.For<IObservers>();
        routing.GetTable(EventStore).Returns(ObserverRoutingTable.From(new ObserverDefinitionRegistrySnapshot(1, _definitions.ToFrozenDictionary(definition => definition.Identifier))));
        _queue.Dispose();
        _queue = new AppendedEventsQueue(
            _taskFactory,
            _grainFactory,
            Substitute.For<IMeter<AppendedEventsQueue>>(),
            Options.Create(new ChronicleOptions
            {
                Observers = new()
                {
                    DormantSafetyNet = SafetyNetSeconds,
                    StuckBehindAfter = threshold,
                    RepairStuckProjectionSubscriptions = repairStuckProjectionSubscriptions
                }
            }),
            Logger,
            storage: _storage,
            routing: routing)
        {
            CatchupTimeProvider = _clock,
            Metrics = CreateMetrics()
        };
        _queue.Identify(new EventSequenceKey(_eventSequence, EventStore, Namespace), 0);
        await _queue.ReadInstances();
    }

    protected async Task RunAfter(TimeSpan elapsed)
    {
        _clock.Advance(elapsed);
        await _queue.RunDormantSafetyNet();
    }

    void Establish()
    {
        StoreState(_observerKey.ObserverId);
        _observerStates.GetAll().Returns(_ => Task.FromResult<IEnumerable<ObserverState>>(_states.Values.ToArray()));
        _tails[_eventType.Id] = 7;
    }
}
