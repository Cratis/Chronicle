// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_two_calls_hold_both_locks : given.an_observer_with_controlled_persistence
{
    readonly EventSequenceId _otherSequence = new("other-sequence");
    readonly given.held_storage_operation<bool> _write = new();
    Exception? _callFailure;

    async Task Because()
    {
        _writes.BeforeWrite = () => _write.Invoke();

        // The first call holds the state write lock, the second the alert lock while it waits for the first.
        var holdingStateWrite = _observer.GrantObserverWideBeforeStart(ClaimHolderKind.ObserverCatchUp, 0UL);
        await _write.WaitForStart();
        var holdingAlertMutation = _observer.FailedPartitionPartiallyRecovered("partition", 43UL);

        _definition.State = _definition.State with { EventSequenceId = _otherSequence };
        _write.Fail(new ObserverKeyDoesNotMatchDefinition(_observerKey, _otherSequence));
        _callFailure = await Catch.Exception(() =>
            Task.WhenAll(holdingStateWrite, holdingAlertMutation).WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
    }

    [Fact] void should_finish_both_calls() => _callFailure.ShouldBeNull();
    [Fact] async Task should_be_unsubscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
}
