// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_a_from_event_sets_the_join_property;

public class and_it_is_also_the_key_property : given.an_order_joined_to_its_customer
{
    protected override PropertyPath JoinProperty => "id";

    protected override PropertyExpression OrderKey => "customerId";

    async Task Because()
    {
        await CustomerRegistered(FirstCustomer, "Ada");
        await OrderPlaced(FirstCustomer);
    }

    [Fact] void should_count_the_joined_event_once() => StoredOrder(FirstCustomer)["registrations"].ShouldEqual(1);
    [Fact] void should_look_up_the_joined_event_once() => _eventSequenceStorage.Received(1).TryGetLastEventBefore("CustomerRegistered", FirstCustomer, Arg.Any<EventSequenceNumber>());
}
