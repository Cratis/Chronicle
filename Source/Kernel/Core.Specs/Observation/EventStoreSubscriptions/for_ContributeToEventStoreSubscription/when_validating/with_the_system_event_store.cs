// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.when_validating;

public class with_the_system_event_store
{
    [Theory]
    [InlineData("System", "target", true, false)]
    [InlineData("source", "System", false, true)]
    [InlineData("source", "sYsTeM", false, true)]
    [InlineData("source", "target", false, false)]
    public void should_refuse_exactly_the_reserved_store(string source, string target, bool sourceRefused, bool targetRefused)
    {
        var result = new ContributeToEventStoreSubscriptionValidator().Validate(new ContributeToEventStoreSubscription(source, target, "subscription", "source-owner", [new() { Id = "first", Generation = 1 }], EventGenerationDelivery.Compatibility, []));

        result.Errors.Exists(_ => string.Equals(_.PropertyName, nameof(ContributeToEventStoreSubscription.EventStore), StringComparison.OrdinalIgnoreCase)).ShouldEqual(sourceRefused);
        result.Errors.Exists(_ => string.Equals(_.PropertyName, nameof(ContributeToEventStoreSubscription.TargetEventStore), StringComparison.OrdinalIgnoreCase)).ShouldEqual(targetRefused);
    }
}
