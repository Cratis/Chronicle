// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintIndexReplay.when_folding;

public class and_the_key_store_fails : given.a_replay
{
    readonly SubjectProtection _protection = new();
    readonly ExpandoObjectConverter _expando = new(new TypeFormats());
    readonly List<bool> _completedWhileDown = [];

    async Task Establish()
    {
        var schema = await JsonSchema.FromJsonAsync("""{"type":"object","properties":{"email":{"type":"string","compliance":[{"metadataType":"PII","details":""}]}}}""");
        var stored = await _protection.Manager.Apply(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, schema, "source", new JsonObject { ["email"] = "private" });
        var manager = _protection.ManagerWithUnreadableFence(new TimeoutException());
        _types.Configure().GetFor(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration?>()).Returns(new EventTypeSchema(new("Claimed", 1), EventTypeOwner.None, EventTypeSource.Code, schema));
        _converter.ToJsonObject(Arg.Any<ExpandoObject>(), schema).Returns(call => _expando.ToJsonObject(call.Arg<ExpandoObject>(), schema));
        _converter.ToExpandoObject(Arg.Any<JsonObject>(), schema).Returns(call => _expando.ToExpandoObject(call.Arg<JsonObject>(), schema));
        _metadata.ReleaseReportingBlankedPaths(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), schema, Arg.Any<string>(), Arg.Any<JsonObject>())
            .Returns(call => manager.ReleaseReportingBlankedPaths(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, schema, call.ArgAt<string>(3), call.ArgAt<JsonObject>(4)));
        Event(0, "source", "Claimed", stored["email"]!.GetValue<string>());
        Start();

        for (var turn = 0; turn < 6; turn++)
        {
            _completedWhileDown.Add((await _replay.Continue()).IsCompleted);
        }

        manager = _protection.Manager;
    }

    async Task Because() => _result = await _replay.Continue();

    [Fact] void should_not_complete_while_the_key_store_is_down() => _completedWhileDown.ShouldNotContain(true);
    [Fact] async Task should_claim_the_value_after_recovery() => (await Values("source")).ShouldContainOnly(Hash("private").Value);
}
