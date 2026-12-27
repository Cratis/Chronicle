// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_the_container_format_changes;

public class and_a_write_is_made_exactly_once : given.a_sink_choosing_its_time_mode
{
    UpdateOptions? _options;

    void Establish()
    {
        Holds(Primary, TimeOfDayFormat.Text);
        _database.RunCommandAsync(Arg.Any<Command<BsonDocument>>(), Arg.Any<ReadPreference>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new BsonDocument("setName", "rs0")));
        _primary.UpdateOneAsync(Arg.Any<IClientSessionHandle>(), Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _options = call.ArgAt<UpdateOptions>(3);
                return Task.FromResult<UpdateResult>(new UpdateResult.Acknowledged(1, 1, null));
            });
    }

    Task Because() => _sink.ApplyChangesWithResult(_firstKey, Changes(1), 1UL, SinkWriteMode.ExactlyOnce);

    [Fact] void should_hint_the_container_index() => _options!.Hint.ShouldEqual((BsonValue)TextTimeContainer.IndexName);
    [Fact] void should_bypass_the_validator() => (_options!.BypassDocumentValidation ?? false).ShouldBeTrue();
}
