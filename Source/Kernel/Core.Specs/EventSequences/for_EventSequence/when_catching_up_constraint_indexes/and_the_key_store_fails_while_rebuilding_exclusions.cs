// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_catching_up_constraint_indexes;

public class and_the_key_store_fails_while_rebuilding_exclusions : given.a_catching_up_sequence
{
    readonly SubjectProtection _protection = new();
    readonly ExpandoObjectConverter _expando = new(new TypeFormats());
    EventSequenceNumber? _boundaryWhileDown;
    protected override EventSequenceNumber InitialNext => 4;
    protected override UniqueConstraintMode UniqueMode => UniqueConstraintMode.PerValue;

    async Task Establish()
    {
        var schema = JsonSchema.FromJson("""{"type":"object","properties":{"email":{"type":"string","compliance":[{"metadataType":"PII","details":""}]}}}""");
        var stored = await _protection.Manager.Apply(EventStore, Namespace, schema, "protected", new JsonObject { ["email"] = "live" });
        var manager = _protection.ManagerWithUnreadableFence(new TimeoutException());

        await Seed(0, "protected", email: "old");
        await Seed(1, "other", email: "other");
        await Seed(3, "protected", new(_eventType.Id, new EventTypeGeneration(2)), stored["email"]!.GetValue<string>());
        await Hold("protected", "live");
        _stateStorage.State.ConstraintIndexCatchUpBelow = 3;
        await _log.SaveState(_stateStorage.State);
        await Reactivate();
        _eventSequence.ConstraintIndexTimeProvider = _clock;

        _eventTypesStorage.GetFor(_eventType.Id, new EventTypeGeneration(2))
            .Returns(new EventTypeSchema(new(_eventType.Id, new EventTypeGeneration(2)), EventTypeOwner.Server, EventTypeSource.Code, schema));
        _expandoObjectConverter.ToJsonObject(Arg.Any<ExpandoObject>(), schema).Returns(call => _expando.ToJsonObject(call.Arg<ExpandoObject>(), schema));
        _expandoObjectConverter.ToExpandoObject(Arg.Any<JsonObject>(), schema).Returns(call => _expando.ToExpandoObject(call.Arg<JsonObject>(), schema));
        _complianceManager.ReleaseReportingBlankedPaths(Arg.Any<Concepts.EventStoreName>(), Arg.Any<Concepts.EventStoreNamespaceName>(), schema, Arg.Any<string>(), Arg.Any<JsonObject>())
            .Returns(call => manager.ReleaseReportingBlankedPaths(EventStore, Namespace, schema, call.ArgAt<string>(3), call.ArgAt<JsonObject>(4)));

        await Tick();
        _boundaryWhileDown = _stateStorage.State.ConstraintIndexCatchUpBelow;
        manager = _protection.Manager;
    }

    async Task Because()
    {
        _clock.Advance(TimeSpan.FromMinutes(2));
        await Tick();
    }

    [Fact] void should_keep_the_catch_up_pending_while_the_key_store_is_down() => _boundaryWhileDown.ShouldNotBeNull();
    [Fact] void should_finish_the_catch_up_after_recovery() => _stateStorage.State.ConstraintIndexCatchUpBelow.ShouldBeNull();
    [Fact] async Task should_not_exclude_the_whole_source() => (await Values("protected")).ShouldContain(Hash("old"));
}
