// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_deactivating;

/// <summary>
/// A retired activation flushes its pending snapshot on deactivation. The fence refuses it, so nothing is written and
/// the deactivation still completes.
/// </summary>
public class and_the_fence_refuses_the_flush : given.a_log_whose_state_writes_are_refused_by_the_fence
{
    protected int _snapshotsBefore;
    Exception? _error;

    async Task Establish()
    {
        // The first append after activation writes the state, so only the second leaves a snapshot pending.
        await AppendAnEvent();
        await AppendAnEvent();
        _snapshotsBefore = _snapshots.Snapshots.Count;
        _refuseWrites = true;
    }

    async Task Because() => _error = await Cratis.Specifications.Catch.Exception(() => _eventSequence.OnDeactivateAsync(new DeactivationReason(DeactivationReasonCode.None, string.Empty), CancellationToken.None));

    [Fact] void should_attempt_the_flush() => _refusedWrites.ShouldEqual(1);
    [Fact] void should_complete_the_deactivation() => _error.ShouldBeNull();
    [Fact] void should_drop_the_snapshot() => _snapshots.Snapshots.Count.ShouldEqual(_snapshotsBefore);
}
