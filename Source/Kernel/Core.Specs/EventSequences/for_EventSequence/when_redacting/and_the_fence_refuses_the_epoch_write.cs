// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_redacting;

/// <summary>
/// The mutation epoch is persisted before a mutation starts. When the fence refuses that write the mutation must not
/// proceed, and the caller must see the typed refusal.
/// </summary>
public class and_the_fence_refuses_the_epoch_write : given.a_log_whose_state_writes_are_refused_by_the_fence
{
    Exception? _error;

    void Establish() => _refuseWrites = true;

    async Task Because() => _error = await Cratis.Specifications.Catch.Exception(() => _eventSequence.Redact(0UL, RedactionReason.Unknown, CorrelationId.New(), [], Identity.System));

    [Fact] void should_refuse_the_mutation_with_the_typed_error() => _error.ShouldBeOfExactType<NamespaceCommitRejected>();
    [Fact] void should_not_redact_anything() => _eventSequenceStorage.DidNotReceiveWithAnyArgs().Redact(default!, default!, default!, default!, default!, default);
    [Fact] void should_write_nothing() => _snapshots.Snapshots.ShouldBeEmpty();
    [Fact] void should_retire_the_activation() => _silo.GrainRuntime.Mock.Invocations.Count(invocation => invocation.Method.Name == nameof(IGrainRuntime.DeactivateOnIdle)).ShouldEqual(1);
}
