// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_projecting_an_event_fails;

public class and_reading_the_joined_event_works_on_the_retry : given.two_orders_with_a_total
{
    AppendedEvent _placed;
    Exception _failure;

    async Task Establish()
    {
        _placed = await OrderPlaced(FirstOrder, 42);
        _readFailure = new TimeoutException();
        _failure = await Catch.Exception(() => Handle(_placed));
        _readFailure = null;
    }

    Task Because() => Handle(_placed);

    [Fact] void should_fail_the_event_while_the_joined_event_cannot_be_read() => _failure.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_map_the_properties_of_the_event() => Stored(FirstOrder, "total").ShouldEqual(42m);
    [Fact] void should_join_the_registered_customer() => Stored(FirstOrder, "customerName").ShouldEqual("Ada");
}
