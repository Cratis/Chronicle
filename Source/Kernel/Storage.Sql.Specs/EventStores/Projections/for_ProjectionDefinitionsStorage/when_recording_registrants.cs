// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections.for_ProjectionDefinitionsStorage;

public class when_recording_registrants : given.a_populated_definition
{
    [Fact]
    async Task should_keep_the_latest_registrant_across_saves_and_remove_it_with_the_definition()
    {
        var other = (ProjectionId)"other";
        await _storage.Save(_definition);
        (await _storage.GetRegistrants()).ShouldBeEmpty();

        await _storage.SetRegistrants(new Dictionary<ProjectionId, string> { [_definition.Identifier] = "first", [other] = "another" });
        await _storage.SetRegistrants(new Dictionary<ProjectionId, string> { [_definition.Identifier] = "second" });
        await _storage.Save(_definition);
        var recorded = await _storage.GetRegistrants();

        await _storage.DeleteWithRegistrant(_definition.Identifier);
        var afterDelete = await _storage.GetRegistrants();

        recorded[_definition.Identifier].ShouldEqual("second");
        recorded[other].ShouldEqual("another");
        afterDelete.Keys.ShouldContainOnly(other);
    }
}
