// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Projections.for_ProjectionDefinitionsStorage;

public class when_saving_a_registering_version : Specification
{
    readonly ProjectionDefinition _definition = new(ProjectionOwner.Server, EventSequenceId.Log, "projection", "model", true, true, new(), new Dictionary<EventType, FromDefinition>(), new Dictionary<EventType, JoinDefinition>(), new Dictionary<PropertyPath, ChildrenDefinition>(), [], new(new Dictionary<PropertyPath, string>(), false), new Dictionary<EventType, RemovedWithDefinition>(), new Dictionary<EventType, RemovedWithJoinDefinition>()) { Version = "2.1.0" };
    readonly ProjectionDefinitionsStorage _storage = new();

    async Task Establish() => await _storage.Save(_definition);

    [Fact] async Task should_preserve_the_version() => (await _storage.Get(_definition.Identifier)).Version.ShouldEqual("2.1.0");

    [Fact]
    async Task should_only_change_the_version_and_allow_an_idempotent_retry()
    {
        (await _storage.TrySetVersion((ProjectionId)"missing", null, null)).ShouldBeFalse();
        (await _storage.TrySetVersion(_definition.Identifier, "2.1.0", "2.2.0")).ShouldBeTrue();
        (await _storage.TrySetVersion(_definition.Identifier, "2.1.0", "2.2.0")).ShouldBeTrue();
        (await _storage.TrySetVersion(_definition.Identifier, "2.1.0", "2.0.0")).ShouldBeFalse();

        (await _storage.Get(_definition.Identifier)).ShouldEqual(_definition with { Version = "2.2.0" });
    }
}
