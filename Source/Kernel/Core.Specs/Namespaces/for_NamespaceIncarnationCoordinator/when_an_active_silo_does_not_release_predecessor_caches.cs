// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_an_active_silo_does_not_release_predecessor_caches : given.a_coordinator
{
    Exception? _failure;
    NamespaceLifecycle _removed;

    void Establish()
    {
        var previous = NamespaceIncarnationId.New();
        _state = _removed = NamespaceLifecycle.Open(_name, previous, _clock.GetUtcNow()) with { Revision = 41, Status = NamespaceLifecycleStatus.Removed };
        _markerState = new(previous, false, 0);
        _effects.ForgetPredecessor(Arg.Any<NamespaceLifecycle>()).Returns(_ => Task.FromException(new NamespacePredecessorCachesNotReleased("store", _name)));
    }

    async Task Because() => _failure = await Catch.Exception(() => _coordinator.Ensure(false));

    [Fact] void should_report_that_release_was_not_acknowledged() => _failure.ShouldBeOfExactType<NamespacePredecessorCachesNotReleased>();
    [Fact] void should_leave_the_removed_lifecycle_unchanged() => _state.ShouldEqual(_removed);
    [Fact] void should_not_write_a_lifecycle() => _writes.ShouldBeEmpty();
    [Fact] async Task should_not_install_a_wake() => await _effects.DidNotReceive().EnsureWake(Arg.Any<long>());
    [Fact] async Task should_not_open_the_marker() => await _marker.DidNotReceive().TryOpen(Arg.Any<NamespaceIncarnationId>(), Arg.Any<NamespaceIncarnationId?>());
}
