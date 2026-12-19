// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Projections.for_ProjectionDefinitionsStorage;

public class when_recording_registrants : Specification
{
    static readonly ProjectionId _other = (ProjectionId)"other";
    readonly ProjectionDefinition _definition = new(ProjectionOwner.Server, EventSequenceId.Log, "projection", "model", true, true, new(), new Dictionary<EventType, FromDefinition>(), new Dictionary<EventType, JoinDefinition>(), new Dictionary<PropertyPath, ChildrenDefinition>(), [], new(new Dictionary<PropertyPath, string>(), false), new Dictionary<EventType, RemovedWithDefinition>(), new Dictionary<EventType, RemovedWithJoinDefinition>());
    readonly ProjectionDefinitionsStorage _storage = new();
    IReadOnlyDictionary<ProjectionId, string> _beforeAny;
    IReadOnlyDictionary<ProjectionId, string> _recorded;
    IReadOnlyDictionary<ProjectionId, string> _afterDelete;

    async Task Because()
    {
        await _storage.Save(_definition);
        _beforeAny = await _storage.GetRegistrants();
        await _storage.SetRegistrants(new Dictionary<ProjectionId, string> { [_definition.Identifier] = "first", [_other] = "another" });
        await _storage.SetRegistrants(new Dictionary<ProjectionId, string> { [_definition.Identifier] = "second" });
        await _storage.Save(_definition);
        _recorded = await _storage.GetRegistrants();
        await _storage.Delete(_definition.Identifier);
        _afterDelete = await _storage.GetRegistrants();
    }

    [Fact] void should_have_no_registrants_for_a_definition_saved_without_one() => _beforeAny.ShouldBeEmpty();
    [Fact] void should_keep_the_latest_registrant_across_saves() => _recorded[_definition.Identifier].ShouldEqual("second");
    [Fact] void should_keep_the_registrant_of_another_projection() => _recorded[_other].ShouldEqual("another");
    [Fact] void should_remove_the_registrant_with_the_definition() => _afterDelete.Keys.ShouldContainOnly(_other);
}
