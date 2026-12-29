// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_removing_after_unsubscribing_during_a_leave : given.an_unsubscribe_interleaving_with_catch_up
{
    int _writeAttemptsAtDeletion;

    void Establish() => _eventStoreNamespaceStorage.Observers.Delete(_observerId).Returns(_ =>
    {
        _writeAttemptsAtDeletion = _writes.Attempts;
        return Task.CompletedTask;
    });

    void Because()
    {
        var (removal, caughtUp) = InterleaveWithLeaving(UnsubscribeAndRemove);
        ResumeJobLookup();
        _leave.SetResult();
        _turns.Complete(removal, caughtUp);
        _turns.Complete(_turns.Call(() => _observer.OnDeactivateAsync(new DeactivationReason(DeactivationReasonCode.ApplicationRequested, "Spec"), default)));
    }

    [Fact] async Task should_delete_the_observer() => await _eventStoreNamespaceStorage.Observers.Received(1).Delete(_observerId);
    [Fact] void should_not_write_observer_state_after_deletion() => _writes.Attempts.ShouldEqual(_writeAttemptsAtDeletion);

    async Task UnsubscribeAndRemove()
    {
        await _observer.Unsubscribe();
        await _observer.Remove();
    }
}
