// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_clearing_a_replay;

public class and_the_guard_refuses_it : given.sink_collections_over_a_substituted_database
{
    Exception _error;

    protected override TimeOfDayFormat Requested => TimeOfDayFormat.Text;

    void Establish()
    {
        Holds(Primary, TimeOfDayFormat.Date);
        Holds(Shadow, TimeOfDayFormat.Date);
    }

    // Without the replay route the collection to clear is the read model itself.
    async Task Because() => _error = await Catch.Exception(_collections.ClearValidatedReplay);

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] void should_drop_nothing() => _database.DidNotReceive().DropCollectionAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
}
