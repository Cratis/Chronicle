// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Testing.Events;

namespace Cratis.Chronicle.Testing.ReadModels.for_ProjectionReadModelProcessor;

public class when_an_event_lacks_the_every_event_key : Specification
{
    EventStoreForTesting _store;
    IReadOnlyDictionary<EventSourceId, ActivityByName> _instances;

    void Establish() => _store = new EventStoreForTesting();

    async Task Because()
    {
        var definition = new Contracts.Projections.ProjectionDefinition
        {
            Identifier = Guid.NewGuid().ToString(),
            ReadModel = typeof(ActivityByName).FullName!,
            IsActive = true,
            InitialModelState = "{}",
            SubscribesToAllEvents = true,
            All = new()
            {
                Key = "name",
                Properties = new Dictionary<string, string> { ["eventCount"] = "$count" }
            }
        };

        (_, _instances) = await ProjectionReadModelProcessor.Process<ActivityByName>(
            definition,
            [
                (new EventSourceId("first"), new ThingOpened("Acme")),
                (new EventSourceId("second"), new ThingTouched("poke")),
                (new EventSourceId("third"), new ThingOpened("Acme"))
            ],
            new ReadModelFoldContext(_store, _store.EventTypes, _store.JsonSchemaGenerator, _store.ServiceProvider, typeof(ActivityByName)));
    }

    [Fact] void should_only_have_an_instance_for_the_key_that_was_present() => _instances.Keys.ShouldContainOnly(new EventSourceId("Acme"));
    [Fact] void should_only_count_events_with_the_key() => _instances[new EventSourceId("Acme")].EventCount.ShouldEqual(2);

    public record ActivityByName(string Id, int EventCount);
}
