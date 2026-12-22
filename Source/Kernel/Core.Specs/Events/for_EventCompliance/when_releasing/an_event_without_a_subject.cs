// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing;

public class an_event_without_a_subject : given.all_dependencies
{
    const string ProtectedContent = """{"name":"protected"}""";
    static readonly EventType _unprotectedGeneration = new(SomeEventType.Id, 2);
    static readonly JsonSchema _unprotected = JsonSchema.FromJson("""{"type":"object","properties":{"quantity":{"type":"integer","default":42}}}""");
    static readonly JsonSchema _protected = JsonSchema.FromJson("""
        {"type":"object","properties":{
          "name":{"type":"string","compliance":[{"metadataType":"PII","details":""}]},
          "quantity":{"type":"integer","default":42}
        }}
        """);

    AppendedEvent _stored;
    AppendedEvent _result;

    void Establish()
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)["name"] = "protected";
        _stored = new AppendedEvent(EventContext.Empty with { EventType = SomeEventType, Subject = null! }, content)
        {
            GenerationalContent = new Dictionary<int, string> { [1] = ProtectedContent, [2] = "{}" }
        };
    }

    async Task Because() => _result = (await _compliance.ReleaseStrict([_stored], new Dictionary<EventType, EventTypeSchema>
    {
        [SomeEventType] = new(SomeEventType, EventTypeOwner.Client, EventTypeSource.Code, _protected),
        [_unprotectedGeneration] = new(_unprotectedGeneration, EventTypeOwner.Client, EventTypeSource.Code, _unprotected)
    })).Single();

    [Fact] void should_leave_protected_current_content_unchanged() => _result.Content.ShouldBeSame(_stored.Content);
    [Fact] void should_leave_protected_generation_content_unchanged() => _result.GenerationalContent[1].ShouldEqual(ProtectedContent);
    [Fact] void should_fill_verified_unprotected_generation_content() => JsonNode.Parse(_result.GenerationalContent[2])!["quantity"]!.GetValue<int>().ShouldEqual(42);
}
