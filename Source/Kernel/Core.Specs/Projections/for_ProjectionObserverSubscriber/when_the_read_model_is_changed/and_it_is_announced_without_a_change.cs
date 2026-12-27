// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed;

public class and_it_is_announced_without_a_change : given.a_subscriber_that_has_handled_an_event
{
    async Task Because()
    {
        Announce(_readModel with { Schemas = new Dictionary<ReadModelGeneration, Schemas.JsonSchema>(_readModel.Schemas) });
        await Deliver(_nextEvent);
    }

    [Fact] void should_keep_the_pipeline() => _ = _cachedPipeline.Received(1).Handle(_nextEvent);
    [Fact] void should_not_build_another_projection() => _ = _factory.DidNotReceive().Create(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ReadModelDefinition>());
}
