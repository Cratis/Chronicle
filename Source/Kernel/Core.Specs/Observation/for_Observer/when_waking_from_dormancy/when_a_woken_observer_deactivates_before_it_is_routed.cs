// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_a_woken_observer_deactivates_before_it_is_routed : given.a_dormant_client_observer
{
    protected override int ResumeMaxEvents => 1;

    void Establish() => Append(EventAt(0), EventAt(1));

    async Task Because()
    {
        await Wake();
        await _observer.OnDeactivateAsync(new DeactivationReason(DeactivationReasonCode.ShuttingDown, "Shutdown"), default);
        await FinishWake();
    }

    [Fact] void should_not_ask_for_a_catch_up() => CatchUpsStarted.ShouldEqual(0);
    [Fact] void should_keep_the_cursor_where_it_was() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(0UL);
    [Fact] void should_keep_the_record_the_next_activation_resumes_from() => _stateStorage.State.DurableSubscription.ShouldNotBeNull();
}
