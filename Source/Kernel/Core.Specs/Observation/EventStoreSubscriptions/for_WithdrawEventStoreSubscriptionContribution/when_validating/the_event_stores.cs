// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_WithdrawEventStoreSubscriptionContribution.when_validating;

public class the_event_stores
{
    [Theory]
    [InlineData("source", "target", "")]
    [InlineData("System", "target", "eventStore")]
    [InlineData("source", "System", "targetEventStore")]
    [InlineData("source", "sYsTeM", "targetEventStore")]
    [InlineData("", "target", "eventStore")]
    [InlineData("source", "", "targetEventStore")]
    [InlineData(null, "target", "eventStore")]
    [InlineData("source", null, "targetEventStore")]
    public void should_refuse_exactly_the_missing_or_reserved_store(string? source, string? target, string refused)
    {
        var result = new WithdrawEventStoreSubscriptionContributionValidator().Validate(new WithdrawEventStoreSubscriptionContribution(Store(source), Store(target), "subscription", "source-owner"));

        string.Join(',', result.Errors.Select(_ => _.PropertyName).Distinct()).ShouldEqual(refused);
    }

    static EventStoreName Store(string? name) => name is null ? null! : new EventStoreName(name);
}
