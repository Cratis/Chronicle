// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sinks.when_the_definition_changes_during_a_replay;

/// <summary>
/// The new schema stores the property as a UUID; the sink kept for the replay does not know it and would store text.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_new_property_would_be_stored_in_another_form(MongoDBFixture fixture) : a_sink_factory_over_mongodb(fixture)
{
    const string Original = """{ "type": "object", "properties": { "id": { "type": "string" }, "name": { "type": "string" } } }""";
    const string Changed = """{ "type": "object", "properties": { "id": { "type": "string" }, "name": { "type": "string" }, "reference": { "type": "string", "format": "guid" }, "note": { "type": "string" } } }""";

    string _error = string.Empty;
    bool _stored;

    protected override async Task Establish()
    {
        var sink = await Sinks.GetFor(Definition(Original));
        await sink.BeginReplay(Replay);
        var replacement = await Sinks.GetFor(Definition(Changed));

        // The write may be refused by throwing or be reported as a failed partition.
        var failures = new List<FailedPartition>();
        try
        {
            failures.AddRange(await Set(replacement, "thing", "reference", "4f8b1a52-3c5e-4a8f-9d2b-6a1c0e7f9b31"));
            failures.AddRange(await replacement.EndBulk());
        }
        catch (Exception error)
        {
            _error = error.Message;
        }

        _error += string.Concat(failures.Select(failure => failure.Reason));
        _stored = (await DocumentIn(ReplayName, "thing"))?.Contains("reference") == true ||
            (await DocumentIn(ContainerName, "thing"))?.Contains("reference") == true;
    }

    [Fact] void should_not_store_the_value() => _stored.ShouldBeFalse();
    [Fact] void should_name_the_read_model() => _error.ShouldContain("replaced-sink-model");
    [Fact] void should_say_that_the_new_definition_waits_for_the_replay() => _error.ShouldContain("replay");
}
