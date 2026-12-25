// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_a_from_event_sets_the_join_property;

public class and_a_later_event_sets_the_same_value : given.an_order_joined_to_its_customer
{
    async Task Establish()
    {
        await CustomerRegistered(FirstCustomer, "Ada");
        await OrderPlaced(FirstCustomer);
    }

    Task Because() => OrderChanged(FirstCustomer);

    [Fact] void should_accumulate_the_joined_event_again() => StoredOrder()["registrations"].ShouldEqual(2);
}
