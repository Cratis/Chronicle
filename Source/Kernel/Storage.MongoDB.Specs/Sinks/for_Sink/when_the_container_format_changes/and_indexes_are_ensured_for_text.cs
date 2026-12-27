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

    [Fact] void should_create_the_container_index_first() => _created[0].ShouldEqual(TextTimeContainer.IndexName);
    [Fact] void should_create_other_declared_indexes_under_reserved_names() => _created.Skip(1).All(_ => _.StartsWith($"{TextTimeContainer.IndexName}_", StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_not_create_an_index_on_the_key_of_the_ordinary_one() => _created.Count.ShouldEqual(2);
    [Fact] void should_warn_about_the_ordinary_index() => _logger.Warnings.Count().ShouldEqual(1);
}
