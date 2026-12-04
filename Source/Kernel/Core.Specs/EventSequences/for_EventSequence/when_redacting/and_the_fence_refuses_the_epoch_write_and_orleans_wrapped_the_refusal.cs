// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_redacting;

/// <summary>
/// Orleans wraps the storage failure; the caller must still see the typed refusal, not the wrapper.
/// </summary>
public class and_the_fence_refuses_the_epoch_write_and_orleans_wrapped_the_refusal : given.a_log_whose_state_writes_are_refused_by_the_fence
{
    Exception? _error;

    protected override Exception Refusal => new OrleansException("Error from storage provider", new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch));

    void Establish() => _refuseWrites = true;

    async Task Because() => _error = await Cratis.Specifications.Catch.Exception(() => _eventSequence.Redact(0UL, RedactionReason.Unknown, CorrelationId.New(), [], Identity.System));

    [Fact] void should_refuse_the_mutation_with_the_typed_error() => _error.ShouldBeOfExactType<NamespaceCommitRejected>();
    [Fact] void should_not_redact_anything() => _eventSequenceStorage.DidNotReceiveWithAnyArgs().Redact(default!, default!, default!, default!, default!, default);
    [Fact] void should_retire_the_activation() => _silo.GrainRuntime.Mock.Invocations.Count(invocation => invocation.Method.Name == nameof(IGrainRuntime.DeactivateOnIdle)).ShouldEqual(1);
}
