// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.InMemory.Projections.for_ProjectionDefinitionsStorage;

public class when_deleting_only_the_definition : given.a_projection_definition
{
    async Task Establish()
    {
        await _storage.Save(_definition);
        await _storage.SetRegistrants(new Dictionary<ProjectionId, string> { [_definition.Identifier] = "app" });
    }

    async Task Because() => await _storage.Delete(_definition.Identifier);

    [Fact] async Task should_remove_the_definition() => (await _storage.GetAll()).ShouldBeEmpty();
    [Fact] async Task should_leave_the_claims_alone() => (await _storage.GetRegistrants()).Keys.ShouldContainOnly(_definition.Identifier);
}
