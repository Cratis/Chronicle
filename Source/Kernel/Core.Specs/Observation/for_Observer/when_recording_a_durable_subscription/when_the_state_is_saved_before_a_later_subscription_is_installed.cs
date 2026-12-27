// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_recording_a_durable_subscription;

/// <summary>
/// A later subscription renews the lifecycle and saves the state before it replaces the one that is recorded.
/// </summary>
public class when_the_state_is_saved_before_a_later_subscription_is_installed : given.a_client_observer
{
    readonly for_Observer.given.blockable_definition_write _definitionWrite = new();
    Guid _earlierLifecycle;
    Guid _renewedLifecycle;
    Guid? _recordedLifecycle;

    public when_the_state_is_saved_before_a_later_subscription_is_installed() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverDefinition) ? _definitionWrite : null!;

    async Task Because()
    {
        await SubscribeClient();
        _earlierLifecycle = _stateStorage.State.AlertLifecycleId;
        _definitionWrite.Block = true;
        var later = _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _client, filters: new ObserverFilters(["b"]));
        try
        {
            await Task.WhenAny(_definitionWrite.Writing.Task, later).WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System);
            _renewedLifecycle = _stateStorage.State.AlertLifecycleId;
            _recordedLifecycle = Recorded!.AlertLifecycleId;
        }
        finally
        {
            _definitionWrite.Release.TrySetResult();
        }

        await later.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System);
    }

    [Fact] void should_have_renewed_the_lifecycle() => _renewedLifecycle.ShouldNotEqual(_earlierLifecycle);
    [Fact] void should_keep_the_stamp_of_the_recorded_subscription() => _recordedLifecycle.ShouldEqual(_earlierLifecycle);
    [Fact] void should_stamp_the_later_subscription_once_installed() => Recorded!.AlertLifecycleId.ShouldEqual(_renewedLifecycle);
}
