// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.InMemory.Projections.for_ProjectionDefinitionsStorage;

public class when_clearing_registrants : given.a_projection_definition
{
    async Task Establish()
    {
        await _storage.Save(_definition);
        await _storage.SetRegistrants(new Dictionary<ProjectionId, string> { [_definition.Identifier] = "app", [(ProjectionId)"stale"] = "another-app" });
    }

    async Task Because() => await _storage.ClearRegistrants();

    [Fact] async Task should_remove_all_claims() => (await _storage.GetRegistrants()).ShouldBeEmpty();
    [Fact] async Task should_keep_the_definition() => (await _storage.GetAll()).ShouldContainOnly(_definition);
}
