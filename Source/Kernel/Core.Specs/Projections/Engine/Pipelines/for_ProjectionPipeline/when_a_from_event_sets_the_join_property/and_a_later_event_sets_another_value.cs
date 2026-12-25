// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_a_from_event_sets_the_join_property;

public class and_a_later_event_sets_another_value : given.an_order_joined_to_its_customer
{
    async Task Establish()
    {
        await CustomerRegistered(FirstCustomer, "Ada");
        await CustomerRegistered(SecondCustomer, "Grace");
        await OrderPlaced(FirstCustomer);
    }

    Task Because() => OrderChanged(SecondCustomer);

    [Fact] void should_copy_from_the_other_joined_event() => StoredOrder()["customerName"].ShouldEqual("Grace");
    [Fact] void should_accumulate_the_other_joined_event() => StoredOrder()["registrations"].ShouldEqual(2);
}
