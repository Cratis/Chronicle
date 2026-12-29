// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_the_container_format_changes;

public class and_it_holds_dates_when_indexes_are_ensured : given.a_sink_choosing_its_time_mode
{
    Exception _error;

    async Task Establish()
    {
        Holds(Primary, TimeOfDayFormat.Text);
        await _modes.Capture();
        Holds(Primary, TimeOfDayFormat.Date);
    }

    async Task Because() => _error = await Catch.Exception(_sink.EnsureIndexes);

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<IncompleteTextTimeContainer>();
    [Fact] void should_not_create_any_index() => _primary.Indexes.DidNotReceive().CreateOneAsync(Arg.Any<CreateIndexModel<BsonDocument>>(), Arg.Any<CreateOneIndexOptions>(), Arg.Any<CancellationToken>());
    [Fact] void should_forget_the_format() => _collections.KnownFormat.ShouldBeNull();
}
