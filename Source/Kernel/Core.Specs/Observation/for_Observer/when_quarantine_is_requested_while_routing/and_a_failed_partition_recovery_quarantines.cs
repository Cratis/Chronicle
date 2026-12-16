// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_quarantine_is_requested_while_routing;

public class and_a_failed_partition_recovery_quarantines : given.an_observer_routing_when_quarantine_is_requested
{
    Task Because() => RequestQuarantineWhileRouting();

    [Fact] Task should_quarantine_the_observer() => ShouldStayQuarantined();
}
