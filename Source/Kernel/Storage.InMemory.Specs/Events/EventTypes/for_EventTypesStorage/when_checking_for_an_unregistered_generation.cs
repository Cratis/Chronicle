// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Events.EventTypes.for_EventTypesStorage;

public class when_checking_for_an_unregistered_generation : given.an_event_type_with_two_generations
{
    bool _hasGeneration;

    async Task Because() => _hasGeneration = await _storage.HasFor(first_generation.Id, 7);

    [Fact] void should_report_that_the_generation_does_not_exist() => _hasGeneration.ShouldBeFalse();
}
