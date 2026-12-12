// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_removing_an_already_removed_expected_incarnation : given.a_coordinator
{
    void Establish()
    {
        _state = NamespaceLifecycle.Open(_name, NamespaceIncarnationId.New(), _clock.GetUtcNow()) with { Revision = 41, Status = NamespaceLifecycleStatus.Removed };
        _markerState = new(_state.Incarnation, false, 0);
    }

    async Task Because() => _result = await _coordinator.Remove(_state.Incarnation);

    [Fact] void should_report_the_removal() => _result.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);
    [Fact] void should_not_write_or_issue_effects() => (_writes.Count + _order.Count).ShouldEqual(0);
}
