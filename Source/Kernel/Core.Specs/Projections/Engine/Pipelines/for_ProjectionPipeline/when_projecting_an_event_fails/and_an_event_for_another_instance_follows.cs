// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_projecting_an_event_fails;

public class and_an_event_for_another_instance_follows : given.two_orders_with_a_total
{
    Exception _failure;

    async Task Establish()
    {
        var withoutAmount = await OrderPlaced(FirstOrder, null);
        _failure = await Catch.Exception(() => Handle(withoutAmount));
    }

    async Task Because() => await Handle(await OrderPlaced(SecondOrder, 42));

    [Fact] void should_fail_the_event_that_cannot_be_projected() => _failure.ShouldNotBeNull();
    [Fact] void should_map_the_properties_of_the_other_instance() => Stored(SecondOrder, "customerId").ShouldEqual(Customer);
    [Fact] void should_add_up_the_other_instance() => Stored(SecondOrder, "total").ShouldEqual(42m);
    [Fact] void should_join_the_other_instance() => Stored(SecondOrder, "customerName").ShouldEqual("Ada");
}
