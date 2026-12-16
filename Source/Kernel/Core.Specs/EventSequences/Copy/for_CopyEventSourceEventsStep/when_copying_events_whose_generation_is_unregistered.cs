// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.EventSequences.Copy.for_CopyEventSourceEventsStep;

public class when_copying_events_whose_generation_is_unregistered : given.the_job_step
{
    void Establish() => _eventTypes.GetFor(_eventTypeId, 1)
        .Returns(Task.FromException<EventTypeSchema>(new MissingEventSchemaForEventType(StoreName, _eventTypeId, 1)));

    async Task Because() => await Perform();

    [Fact] void should_forward_the_stored_content_unchanged() => _appended.Select(_ => _.Content["name"]!.GetValue<string>()).ShouldContainOnly("first", "second");
}
