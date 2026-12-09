// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.when_creating;

public class an_application_with_unreadable_stored_properties : an_existing_application
{
    Exception _error;

    async Task Establish()
    {
        await using var context = new ClusterDbContext(_options);
        await context.Applications.ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Properties, "{"));
    }

    async Task Because() => _error = await Catch.Exception(() => _storage.Create(_original with { Properties = [] }));

    [Fact] void should_rethrow_the_unique_violation() => _error.ShouldBeOfExactType<DbUpdateException>();

    [Fact] async Task should_still_allow_reading_the_application() => (await _storage.GetById(_original.Id))!.Properties.ShouldBeEmpty();
}
