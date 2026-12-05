// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_writing_state;

public class and_a_newer_activation_owns_the_checkpoint : given.an_observer_with_controlled_persistence
{
    int _attemptsBefore;
    int _attemptsAfterRefusal;

    async Task Because()
    {
        _attemptsBefore = _writes.Attempts;
        _writes.BeforeWrite = () => Task.FromException(new StaleObserverStateWriter(_observerId, _observerKey.EventSequenceId));
        await _observer.Unsubscribe();
        _attemptsAfterRefusal = _writes.Attempts;
        _writes.BeforeWrite = () => Task.CompletedTask;
        await _observer.Unsubscribe();
    }

    [Fact] void should_not_retry_the_refused_write() => _attemptsAfterRefusal.ShouldEqual(_attemptsBefore + 1);
    [Fact] void should_seal_the_activation() => _writes.Attempts.ShouldEqual(_attemptsAfterRefusal);
    [Fact] void should_not_recover_ownership() => _eventStoreNamespaceStorage.Observers.DidNotReceive().ClaimOwnership(_observerId, _observerKey.EventSequenceId);
    [Fact] void should_request_deactivation() => _silo.GrainRuntime.Mock.Invocations.Count(invocation => invocation.Method.Name == nameof(IGrainRuntime.DeactivateOnIdle)).ShouldBeGreaterThan(0);
}
