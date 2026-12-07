// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_a_listed_first_reservation_loses_its_compare_and_swap : given.a_coordinator
{
    Exception _error;

    void Establish() => _lifecycle.TryWrite(_name, null, Arg.Any<NamespaceLifecycle>()).Returns(false);

    async Task Because() => _error = await Catch.Exception(() => _coordinator.OpenListedFirst(listed: true));

    [Fact] void should_refuse_admission() => Assert.IsType<NamespaceCommitRejected>(_error).Reason.ShouldEqual(NamespaceCommitRejectionReason.IncarnationMismatch);
    [Fact] void should_not_open_a_marker() => _markerState.ShouldBeNull();
}
