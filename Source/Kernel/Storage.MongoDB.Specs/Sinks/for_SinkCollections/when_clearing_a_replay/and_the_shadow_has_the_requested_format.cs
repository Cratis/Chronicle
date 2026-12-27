// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_clearing_a_replay;

public class and_the_shadow_has_the_requested_format : given.sink_collections_over_a_substituted_database
{
    void Establish()
    {
        Holds(Shadow, TimeOfDayFormat.Date);
        _collections.ResumeValidatedReplay();
    }

    Task Because() => _collections.ClearValidatedReplay();

    [Fact] void should_clear_it() => _shadow.Received(1).DeleteManyAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<CancellationToken>());
    [Fact] void should_keep_it() => _database.DidNotReceive().DropCollectionAsync(Shadow, Arg.Any<CancellationToken>());
}
