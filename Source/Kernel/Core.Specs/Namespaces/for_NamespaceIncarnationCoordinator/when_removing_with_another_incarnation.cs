// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_removing_with_another_incarnation : given.a_coordinator
{
    NamespaceLifecycle _original;
    Exception _error;

    void Establish()
    {
        _state = _original = NamespaceLifecycle.Open(_name, NamespaceIncarnationId.New(), _clock.GetUtcNow());
        _markerState = new(_state.Incarnation, true, 0);
    }

    async Task Because() => _error = await Catch.Exception(() => _coordinator.Remove(NamespaceIncarnationId.New()));

    [Fact] void should_refuse_with_a_mismatch() => _error.ShouldBeOfExactType<NamespaceCommitRejected>();
    [Fact] void should_report_the_incarnation_mismatch() => ((NamespaceCommitRejected)_error).Reason.ShouldEqual(NamespaceCommitRejectionReason.IncarnationMismatch);
    [Fact] void should_not_issue_any_effect() => _order.ShouldBeEmpty();
    [Fact] void should_not_write() => _writes.ShouldBeEmpty();
    [Fact] void should_leave_the_lifecycle_unchanged() => _state.ShouldEqual(_original);
}
