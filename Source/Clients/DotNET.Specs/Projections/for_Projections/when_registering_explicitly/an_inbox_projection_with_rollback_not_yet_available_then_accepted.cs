// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Projections.for_Projections.given;

namespace Cratis.Chronicle.Projections.for_Projections.when_registering_explicitly;

public class an_inbox_projection_with_rollback_not_yet_available_then_accepted : a_failing_inbox_projection_registration
{
    void Establish() => RespondToWithdrawal(new() { Refusal = EventStoreSubscriptionContributionRefusal.NotYetAvailable }, new ContributeToEventStoreSubscriptionResponse { Accepted = true });

    Task Because() => CaptureRegistrationError();

    [Fact] Task should_retry_the_withdrawal_once() => VerifyWithdrawalAttempts(2);
    [Fact] void should_surface_only_the_registration_failure() => _error.ShouldEqual(_registrationFailure);
}
