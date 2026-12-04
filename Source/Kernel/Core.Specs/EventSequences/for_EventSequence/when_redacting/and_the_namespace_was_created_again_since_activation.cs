// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_redacting;

/// <summary>
/// A mutation is only safe while its epoch is persisted. A retired activation cannot persist it into the namespace that
/// replaced its own, so the mutation must not start.
/// </summary>
public class and_the_namespace_was_created_again_since_activation : given.an_event_sequence_that_cannot_persist_state
{
    Exception? _error;

    void Establish() => ((given.EventSequenceThatCannotPersistState)_eventSequence).StateWriteError = new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch);

    async Task Because() => _error = await Cratis.Specifications.Catch.Exception(() => _eventSequence.Redact(0UL, RedactionReason.Unknown, CorrelationId.New(), [], Identity.System));

    [Fact] void should_refuse_the_mutation() => _error.ShouldBeOfExactType<NamespaceCommitRejected>();
    [Fact] void should_not_redact_anything() => _eventSequenceStorage.DidNotReceiveWithAnyArgs().Redact(default!, default!, default!, default!, default!, default);
    [Fact] void should_retire_the_activation() => _silo.GrainRuntime.Mock.Invocations.Count(invocation => invocation.Method.Name == nameof(IGrainRuntime.DeactivateOnIdle)).ShouldEqual(1);
}
