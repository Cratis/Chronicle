// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_replay_is_flushed;

[Collection(MongoDBCollection.Name)]
public class and_it_has_not_ended(MongoDBFixture fixture) : a_sink_factory_over_mongodb(fixture)
{
    const string Schema = """{ "type": "object", "properties": { "id": { "type": "string" }, "name": { "type": "string" } } }""";

    bool _hasOpenWindow;

    protected override async Task Establish()
    {
        var sink = Factory.CreateFor("store", "namespace", Definition(Schema));
        await sink.BeginReplay(Replay);
        await Set(sink, "thing", "name", "Thing");
        await sink.EndBulk();
        _hasOpenWindow = sink.HasOpenWindow;
    }

    [Fact] void should_still_have_an_open_window() => _hasOpenWindow.ShouldBeTrue();
}
