// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_an_active_silo_does_not_release_predecessor_caches : given.a_coordinator
{
    Exception? _failure;

    void Establish()
    {
        var previous = NamespaceIncarnationId.New();
        _state = NamespaceLifecycle.Open(_name, previous, _clock.GetUtcNow()) with { Revision = 41, Status = NamespaceLifecycleStatus.Removed };
        _markerState = new(previous, false, 0);
        _effects.ForgetPredecessor(Arg.Any<NamespaceLifecycle>()).Returns(_ => Task.FromException(new NamespacePredecessorCachesNotReleased("store", _name)));
    }

    async Task Because() => _failure = await Catch.Exception(() => _coordinator.Ensure(false));

    [Fact] void should_report_that_release_was_not_acknowledged() => _failure.ShouldBeOfExactType<NamespacePredecessorCachesNotReleased>();
    [Fact] void should_keep_the_reserved_namespace_preparing() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.Preparing);
    [Fact] void should_leave_the_durable_wake_in_place_without_opening_the_marker() => _order.ShouldEqual(["Wake", "WritePreparing"]);
}
