// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections;

public class when_getting_container_presence : given.sink_collections_over_a_substituted_database
{
    ContainerPresence _existing;
    ContainerPresence _other;

    void Establish() => Holds("things-reverted", TimeOfDayFormat.Date);

    async Task Because()
    {
        _existing = await _collections.GetContainerPresence("things-reverted");
        _other = await _collections.GetContainerPresence("things-reverted-by-another");
    }

    [Fact] void should_have_the_collection_that_exists() => _existing.ShouldEqual(ContainerPresence.Present);
    [Fact] void should_not_have_one_that_does_not() => _other.ShouldEqual(ContainerPresence.Missing);
}
