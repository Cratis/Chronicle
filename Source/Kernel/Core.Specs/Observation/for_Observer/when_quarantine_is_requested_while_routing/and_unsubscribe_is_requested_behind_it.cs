// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_quarantine_is_requested_while_routing;

public class and_unsubscribe_is_requested_behind_it : given.an_observer_routing_when_quarantine_is_requested
{
    Task Because() => RequestQuarantineWhileRouting(() => _observer.TransitionTo<Disconnected>());

    [Fact] Task should_keep_the_observer_quarantined() => ShouldStayQuarantined();
}
