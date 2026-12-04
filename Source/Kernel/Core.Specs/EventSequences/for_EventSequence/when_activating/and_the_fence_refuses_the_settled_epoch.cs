// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_activating;

/// <summary>
/// An activation that finds an interrupted mutation settles its epoch. A retired activation is refused that write; it
/// must still activate, never validate against the odd epoch, and retire itself.
/// </summary>
public class and_the_fence_refuses_the_settled_epoch : given.a_log_whose_state_writes_are_refused_by_the_fence
{
    protected override EventSequenceMutationEpoch InitialMutationEpoch => 5UL;
    protected override bool RefuseFromActivation => true;

    [Fact] void should_have_attempted_the_write() => _refusedWrites.ShouldBeGreaterThan(0);
    [Fact] void should_have_activated() => _eventSequence.ShouldNotBeNull();
    [Fact] void should_keep_the_settled_epoch_in_memory() => _stateStorage.State.MutationEpoch.IsMutating.ShouldBeFalse();
    [Fact] void should_write_nothing() => _snapshots.Snapshots.ShouldBeEmpty();
    [Fact] void should_retire_the_activation() => _silo.GrainRuntime.Mock.Invocations.Count(invocation => invocation.Method.Name == nameof(IGrainRuntime.DeactivateOnIdle)).ShouldEqual(1);
}
