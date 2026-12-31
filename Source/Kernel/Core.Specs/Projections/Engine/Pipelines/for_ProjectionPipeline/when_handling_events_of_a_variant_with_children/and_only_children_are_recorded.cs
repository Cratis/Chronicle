// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_handling_events_of_a_variant_with_children;

public class and_only_children_are_recorded : given.a_card_that_is_a_variant
{
    async Task Because()
    {
        await Labelled("bug");
        await TaskAdded("first", "Write it");
    }

    [Fact] void should_not_store_an_instance() => IsStored.ShouldBeFalse();
}
