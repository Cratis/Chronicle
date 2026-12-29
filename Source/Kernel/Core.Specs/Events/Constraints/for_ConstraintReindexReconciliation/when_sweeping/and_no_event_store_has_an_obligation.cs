// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciliation.when_sweeping;

public class and_no_event_store_has_an_obligation : given.two_event_stores
{
    async Task Because() => await _reconciliation.Sweep();

    [Fact] void should_not_activate_any_grain() => _grainFactory.ReceivedCalls().ShouldBeEmpty();
}
