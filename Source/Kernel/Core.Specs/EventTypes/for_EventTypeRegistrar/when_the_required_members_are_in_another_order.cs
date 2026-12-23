// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar;

[PerFactSpecificationLifecycle]
public class when_the_required_members_are_in_another_order : given.additive_evolution_enabled
{
    const string Properties = """{"first":{"type":"string"},"second":{"type":"string"},"third":{"type":"string"}}""";
    const string Stored = $$"""{"type":"object","required":["first","second"],"properties":{{Properties}}}""";
    const string Reordered = $$"""{"type":"object","required":["second","first"],"properties":{{Properties}}}""";
    const string ReorderedWithAnother = $$"""{"type":"object","required":["third","second","first"],"properties":{{Properties}}}""";
    const string ReorderedWithPersonalData = """{"type":"object","required":["second","first"],"properties":{"second":{"type":"string","compliance":[{"metadataType":"PII","details":""}]},"first":{"type":"string"},"third":{"type":"string"}}}""";

    void Establish() => _definition = StoredEventType("some-event", (1, Stored));

    [Fact]
    async Task should_accept_the_order_and_leave_the_stored_schema()
    {
        var check = (await _subject.Check("test-store", [Registration(Reordered)], _storage)).Single();
        await Register(Reordered);

        check.Accepted.ShouldBeTrue();
        check.Classification.ShouldEqual(nameof(SchemaEvolutionKind.Identical));
        await _eventTypesStorage.DidNotReceive().TryReplaceSchema(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration>(), Arg.Any<JsonSchema>(), Arg.Any<JsonSchema>());
        await _systemEventSequence.DidNotReceive().Append(Arg.Any<EventSourceId>(), Arg.Any<object>());
    }

    [Fact]
    async Task should_refuse_another_required_member()
    {
        var check = (await _subject.Check("test-store", [Registration(ReorderedWithAnother)], _storage)).Single();

        check.Accepted.ShouldBeFalse();
        check.Keyword.ShouldEqual("required");
        (await Catch.Exception(() => Register(ReorderedWithAnother))).ShouldBeOfExactType<EventTypeSchemaChanged>();
    }

    [Fact]
    async Task should_accept_personal_data_marked_on_a_member_that_moved()
    {
        await Register(ReorderedWithPersonalData);

        _definition.Generations.Single().Schema.Properties["second"].Node.ContainsKey("compliance").ShouldBeTrue();
    }
}
