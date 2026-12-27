// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_it_has_been_replaced;

/// <summary>
/// An addition appends on every write, so a refused one must not have written anything before it is tried once more.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_it_is_asked_to_write(MongoDBFixture fixture) : a_sink_factory_over_mongodb(fixture)
{
    const string Schema = """{ "type": "object", "properties": { "id": { "type": "string" }, "name": { "type": "string" }, "children": { "type": "array", "items": { "type": "object", "properties": { "childId": { "type": "string" } } } } } }""";

    bool _retired;
    bool _writeRefused;
    bool _windowRefused;
    int _childrenAfterFirstAttempt;
    int _childrenInTheEnd;

    protected override async Task Establish()
    {
        var definition = Definition(Schema);
        var sink = Factory.CreateFor("store", "namespace", definition);
        await Set(sink, "parent", "name", "Parent");

        _retired = (sink as ICanRetireSink)?.TryRetire() ?? false;

        try
        {
            await AddChild(sink);
        }
        catch (SinkWasReplaced)
        {
            _writeRefused = true;
        }

        _childrenAfterFirstAttempt = await ChildCount();

        // What a caller does: try once more on the current sink, only when the first one refused.
        if (_writeRefused)
        {
            await AddChild(Factory.CreateFor("store", "namespace", definition));
        }

        _childrenInTheEnd = await ChildCount();

        try
        {
            await sink.BeginReplay(Replay);
        }
        catch (SinkWasReplaced)
        {
            _windowRefused = true;
        }
    }

    [Fact] void should_be_retired() => _retired.ShouldBeTrue();
    [Fact] void should_refuse_the_write() => _writeRefused.ShouldBeTrue();
    [Fact] void should_not_write_anything_with_the_retired_sink() => _childrenAfterFirstAttempt.ShouldEqual(0);
    [Fact] void should_apply_the_addition_once() => _childrenInTheEnd.ShouldEqual(1);
    [Fact] void should_refuse_a_new_window() => _windowRefused.ShouldBeTrue();

    static Task AddChild(ISink sink)
    {
        var child = new ExpandoObject();
        ((IDictionary<string, object?>)child)["childId"] = "child";
        var added = new ChildAdded(child, new PropertyPath("children"), new PropertyPath("childId"), "child", ArrayIndexers.NoIndexers);
        return sink.ApplyChanges(KeyFor("parent"), Changeset(added), 2UL);
    }

    async Task<int> ChildCount()
    {
        var parent = await DocumentIn(ContainerName, "parent");
        return parent?.Contains("children") == true ? parent["children"].AsBsonArray.Count : 0;
    }
}
