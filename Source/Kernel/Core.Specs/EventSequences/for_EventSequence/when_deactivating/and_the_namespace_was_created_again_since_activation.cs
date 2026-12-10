// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_deactivating;

/// <summary>
/// The pending snapshot of a retired activation describes the removed namespace. It is refused by the namespace fence,
/// and that refusal must not turn into a failed deactivation.
/// </summary>
public class and_the_namespace_was_created_again_since_activation : given.an_event_sequence_that_cannot_persist_state
{
    Exception? _error;

    async Task Establish()
    {
        ((given.EventSequenceThatCannotPersistState)_eventSequence).StateWriteError = new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch);
        await AppendAnEvent();
    }

    async Task Because() => _error = await Cratis.Specifications.Catch.Exception(() => _eventSequence.OnDeactivateAsync(new DeactivationReason(DeactivationReasonCode.None, string.Empty), CancellationToken.None));

    [Fact] void should_drop_the_snapshot_and_deactivate() => _error.ShouldBeNull();
}
