// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Metrics;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_first_positioned.given;

public class a_new_client_observer : an_observer
{
    protected const string Counter = "chronicle-observer-first-positions";
    protected readonly controlled_observer_state_storage _snapshots = new();
    protected readonly ObserverMetricsRecorder _measurements = new();
    protected readonly RecordingObserverLogger _logs = new();

    public a_new_client_observer() => _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _snapshots : null!;

    protected override ObserverState PersistedObserverState => _snapshots.PersistedState;
    protected override ObserverId _observerId => _measurements.ObserverId;
    protected override ILogger<Observer> CreateLogger() => _logs;
    protected override IMeter<Observer> CreateMeter() => new Meter<Observer>(ObserverMetricsRecorder.SharedMeter);

    protected IEnumerable<IReadOnlyDictionary<string, object?>> FirstPositions => _logs.StructuredInformation("ObserverFirstPositioned");
    protected Task Subscribe(ObserverType type = ObserverType.Reactor) => _observer.Subscribe<IClientOwnedObserverSubscriber>(type, [EventType.Unknown], SiloAddress.Zero);

    async Task Establish()
    {
        // Activation stores a record for the observer, because the base fixture reports it as existing. Remove it, so the observer is new.
        await _snapshots.ClearStateAsync();
    }

    void Destroy() => _measurements.Dispose();
}
