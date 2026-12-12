// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_a_closing_replacement_does_not_match : given.a_coordinator
{
    Exception _error;

    void Establish()
    {
        _state = NamespaceLifecycle.Open(_name, NamespaceIncarnationId.New(), _clock.GetUtcNow()).BeginRemoval(Guid.NewGuid(), _clock.GetUtcNow());
        _markerState = new(_state.Incarnation, true, 0);
    }

    async Task Because() => _error = await Catch.Exception(() => _coordinator.Remove(NamespaceIncarnationId.New()));

    [Fact] void should_refuse_with_a_mismatch() => ((NamespaceCommitRejected)_error).Reason.ShouldEqual(NamespaceCommitRejectionReason.IncarnationMismatch);
    [Fact] void should_not_resume_the_removal() => _order.ShouldBeEmpty();
    [Fact] void should_not_write() => _writes.ShouldBeEmpty();
    [Fact] void should_leave_the_removal_closing() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.Closing);
}
