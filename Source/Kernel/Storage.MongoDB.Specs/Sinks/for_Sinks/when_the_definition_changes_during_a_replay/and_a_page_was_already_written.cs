// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Sinks.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sinks.when_the_definition_changes_during_a_replay;

[Collection(MongoDBCollection.Name)]
public class and_a_page_was_already_written(MongoDBFixture fixture) : a_sink_factory_over_mongodb(fixture)
{
    const string Schema = """{ "type": "object", "properties": { "id": { "type": "string" }, "name": { "type": "string" } } }""";

    bool _laterWriteWasInReplayCollection;
    bool _earlierWriteSurvived;
    bool _laterWriteSurvived;

    protected override async Task Establish()
    {
        var original = Definition(Schema);
        var changed = original with { Indexes = [new IndexDefinition("name")] };

        var sink = await Sinks.GetFor(original);
        await sink.BeginReplay(Replay);
        await Set(sink, "earlier", "name", "Earlier");
        await sink.EndBulk();

        sink = await Sinks.GetFor(changed);
        await Set(sink, "later", "name", "Later");
        await sink.EndBulk();
        _laterWriteWasInReplayCollection = await DocumentIn(ReplayName, "later") is not null;

        await (await Sinks.GetFor(changed)).EndReplay(Replay);
        _earlierWriteSurvived = await DocumentIn(ContainerName, "earlier") is not null;
        _laterWriteSurvived = await DocumentIn(ContainerName, "later") is not null;
    }

    [Fact] void should_write_later_changes_to_the_replay_collection() => _laterWriteWasInReplayCollection.ShouldBeTrue();
    [Fact] void should_keep_the_write_made_before_the_change() => _earlierWriteSurvived.ShouldBeTrue();
    [Fact] void should_keep_the_write_made_after_the_change() => _laterWriteSurvived.ShouldBeTrue();
}
