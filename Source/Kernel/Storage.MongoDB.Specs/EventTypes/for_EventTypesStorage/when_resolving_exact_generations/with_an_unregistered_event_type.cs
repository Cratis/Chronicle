// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Storage.MongoDB.EventTypes.for_EventTypesStorage.when_resolving_exact_generations;

public class with_an_unregistered_event_type : given.a_mocked_event_types_storage
{
    [Theory]
    [InlineData(null)]
    [InlineData(1U)]
    async Task should_report_the_event_type_unknown(uint? generation)
    {
        var exception = await Catch.Exception(() => _storage.GetFor(_eventTypeId, generation is uint value ? new EventTypeGeneration(value) : null));

        exception.ShouldBeOfExactType<UnknownEventType>();
    }
}
