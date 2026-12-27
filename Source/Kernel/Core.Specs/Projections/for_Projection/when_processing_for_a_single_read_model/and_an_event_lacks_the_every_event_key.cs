// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_Projection.when_processing_for_a_single_read_model;

public class and_an_event_lacks_the_every_event_key : given.a_projection_with_initial_values
{
    static readonly EventType _unrelated = new("Unrelated", EventTypeGeneration.First);

    protected override ProjectionDefinition CreateProjectionDefinition()
    {
        var definition = base.CreateProjectionDefinition();
        return definition with { SubscribesToAllEvents = true, FromEvery = definition.FromEvery with { Key = "account" } };
    }

    async Task Because() => _result = await _grain.ProcessForSingleReadModel(
        EventStoreNamespaceName.Default,
        new ExpandoObject(),
        [Event(_created, 0), Event(_unrelated, 1), Event(_updated, 2)]);

    [Fact] void should_apply_the_event_that_follows() => Properties(_result)["value"].ShouldEqual(99);
    [Fact] void should_keep_the_identity() => Properties(_result)["id"].ToString().ShouldEqual("key");
}
