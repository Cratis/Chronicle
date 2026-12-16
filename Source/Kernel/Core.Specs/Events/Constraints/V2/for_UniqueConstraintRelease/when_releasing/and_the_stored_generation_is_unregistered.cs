// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Events.Constraints.V2.for_UniqueConstraintRelease.when_releasing;

public class and_the_stored_generation_is_unregistered : given.a_factory
{
    void Establish()
    {
        SetContent("""{"name":"stored-value"}""");
        var type = _event.Context.EventType;
        _schemas.GetFor(type.Id, type.Generation)
            .Returns(Task.FromException<EventTypeSchema>(new MissingEventSchemaForEventType(Store, type.Id, type.Generation)));
    }

    async Task Because() => _result = await Create();

    [Fact] void should_extract_the_component_from_the_unchanged_content() => _result.Components.Single().Value.ShouldEqual("stored-value");
}
