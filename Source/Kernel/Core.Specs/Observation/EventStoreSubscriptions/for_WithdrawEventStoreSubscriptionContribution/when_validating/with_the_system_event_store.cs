// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_WithdrawEventStoreSubscriptionContribution.when_validating;

public class with_the_system_event_store
{
    [Theory]
    [InlineData("System", "target", true, false)]
    [InlineData("source", "System", false, true)]
    [InlineData("source", "sYsTeM", false, true)]
    [InlineData("source", "target", false, false)]
    public void should_refuse_exactly_the_reserved_store(string source, string target, bool sourceRefused, bool targetRefused)
    {
        var result = new WithdrawEventStoreSubscriptionContributionValidator().Validate(new WithdrawEventStoreSubscriptionContribution(source, target, "subscription", "source-owner"));

        result.Errors.Exists(_ => string.Equals(_.PropertyName, nameof(WithdrawEventStoreSubscriptionContribution.EventStore), StringComparison.OrdinalIgnoreCase)).ShouldEqual(sourceRefused);
        result.Errors.Exists(_ => string.Equals(_.PropertyName, nameof(WithdrawEventStoreSubscriptionContribution.TargetEventStore), StringComparison.OrdinalIgnoreCase)).ShouldEqual(targetRefused);
    }
}
