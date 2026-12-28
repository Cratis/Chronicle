// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections.for_ProjectionDefinitionsStorage;

public class when_deleting_only_the_definition : given.a_populated_definition
{
    const string DropClaims = $"DROP TABLE \"{WellKnownTableNames.ProjectionRegistrants}\"";

    async Task Establish()
    {
        await _storage.Save(_definition);

        // Without the table, any access to the claims fails the delete.
        await using var scope = await _database.EventStore("projections-store");
        await scope.DbContext.Database.ExecuteSqlRawAsync(DropClaims);
    }

    async Task Because() => await _storage.Delete(_definition.Identifier);

    [Fact] async Task should_remove_the_definition_without_accessing_claims() => (await _storage.Has(_definition.Identifier)).ShouldBeFalse();
}
