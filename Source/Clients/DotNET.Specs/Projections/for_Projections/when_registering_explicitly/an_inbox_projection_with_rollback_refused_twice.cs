// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventStoreSubscriptions;
using Cratis.Chronicle.Projections.for_Projections.given;

namespace Cratis.Chronicle.Projections.for_Projections.when_registering_explicitly;

public class an_inbox_projection_with_rollback_refused_twice : a_failing_inbox_projection_registration
{
    void Establish() => RespondToWithdrawal(new() { Refusal = EventStoreSubscriptionContributionRefusal.Contended });

    async Task Because() => _error = await CaptureRegistrationError();

    [Fact] Task should_retry_the_withdrawal_once() => VerifyWithdrawalAttempts(2);
    [Fact] void should_surface_the_original_registration_failure() => ((AggregateException)_error).InnerExceptions[0].ShouldEqual(_registrationFailure);
    [Fact] void should_also_surface_the_cleanup_refusal() => ((ImplicitSubscriptionRefused)((AggregateException)_error).InnerExceptions[1]).Refusal.ShouldEqual(ContributionRefusal.Contended);
}
