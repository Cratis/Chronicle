// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_deactivating;

/// <summary>
/// Orleans surfaces a storage failure wrapped in an <see cref="OrleansException"/>; the refusal must still be recognised
/// as the fence, so it is dropped rather than failing the deactivation.
/// </summary>
public class and_the_fence_refuses_the_flush_and_orleans_wrapped_the_refusal : given.a_log_whose_state_writes_are_refused_by_the_fence
{
    int _snapshotsBefore;
    Exception? _error;

    protected override Exception Refusal => new OrleansException("Error from storage provider", new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch));

    async Task Establish()
    {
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
