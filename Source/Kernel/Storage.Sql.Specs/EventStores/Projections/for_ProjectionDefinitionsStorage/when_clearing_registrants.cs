// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections.for_ProjectionDefinitionsStorage;

public class when_clearing_registrants : given.a_populated_definition
{
    [Fact]
    async Task should_remove_all_claims_and_keep_the_definition()
    {
        await _storage.Save(_definition);
        await _storage.SetRegistrants(new Dictionary<ProjectionId, string> { [_definition.Identifier] = "app", [(ProjectionId)"stale"] = "another-app" });

        await _storage.ClearRegistrants();

        (await _storage.GetRegistrants()).ShouldBeEmpty();
        (await _storage.GetAll()).Select(definition => (definition.Identifier, definition.ReadModel))
            .ShouldContainOnly((_definition.Identifier, _definition.ReadModel));
    }
}
