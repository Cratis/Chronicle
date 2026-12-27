// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_the_container_format_changes;

public class and_indexes_are_ensured_for_text : given.a_sink_choosing_its_time_mode
{
    const string UserIndex = "my_count";
    readonly List<string> _created = [];

    void Establish()
    {
        Holds(Primary, TimeOfDayFormat.Text);
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        cursor.Current.Returns(
        [
            new BsonDocument("name", TextTimeContainer.IndexName),
            new BsonDocument { { "name", UserIndex }, { "key", new BsonDocument("count", 1) } }
        ]);
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false, true, false);
        _primary.Indexes.ListAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(cursor));
        _primary.Indexes.CreateOneAsync(Arg.Any<CreateIndexModel<BsonDocument>>(), Arg.Any<CreateOneIndexOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _created.Add(call.Arg<CreateIndexModel<BsonDocument>>().Options.Name);
                return Task.FromResult(string.Empty);
            });
    }

    Task Because() => _sink.EnsureIndexes();

    [Fact] void should_leave_the_container_index_to_the_creation_of_the_container() => _created.ShouldNotContain(TextTimeContainer.IndexName);
    [Fact] void should_create_the_missing_declared_index_under_its_ordinary_name() => _created.Exists(name => name.StartsWith("chronicle_ix_", StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_use_the_index_the_user_made() => _created.Count.ShouldEqual(1);
    [Fact] void should_not_warn() => _logger.Warnings.ShouldBeEmpty();
}
