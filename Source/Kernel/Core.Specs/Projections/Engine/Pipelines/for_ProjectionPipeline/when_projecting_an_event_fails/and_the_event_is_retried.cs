// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_projecting_an_event_fails;

public class and_the_event_is_retried : given.two_orders_with_a_total
{
    AppendedEvent _withoutAmount;
    Exception _failure;

    async Task Establish()
    {
        _withoutAmount = await OrderPlaced(FirstOrder, null);
        await Catch.Exception(() => Handle(_withoutAmount));
    }

    async Task Because() => _failure = await Catch.Exception(() => Handle(_withoutAmount));

    [Fact] void should_fail_again() => _failure.ShouldNotBeNull();
}
