// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sinks.when_the_definition_changes_during_a_replay;

/// <summary>
/// A guard: text is stored as text with or without the schema declaring the property, so the write is not refused.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_new_property_is_stored_the_same_either_way(MongoDBFixture fixture) : a_sink_factory_over_mongodb(fixture)
{
    const string Original = """{ "type": "object", "properties": { "id": { "type": "string" }, "name": { "type": "string" } } }""";
    const string Changed = """{ "type": "object", "properties": { "id": { "type": "string" }, "name": { "type": "string" }, "reference": { "type": "string", "format": "guid" }, "note": { "type": "string" } } }""";

    readonly List<FailedPartition> _failures = [];
    BsonValue? _stored;

    protected override async Task Establish()
    {
        var sink = await Sinks.GetFor(Definition(Original));
        await sink.BeginReplay(Replay);
        var replacement = await Sinks.GetFor(Definition(Changed));

        _failures.AddRange(await Set(replacement, "thing", "note", "A note"));
        _failures.AddRange(await replacement.EndBulk());
        _failures.AddRange(await replacement.EndReplay(Replay));
        _stored = (await DocumentIn(ContainerName, "thing"))?.GetValue("note", BsonNull.Value);
    }

    [Fact] void should_not_fail_the_write() => _failures.ShouldBeEmpty();
    [Fact] void should_store_the_value_as_text() => _stored.ShouldEqual(new BsonString("A note"));
}
