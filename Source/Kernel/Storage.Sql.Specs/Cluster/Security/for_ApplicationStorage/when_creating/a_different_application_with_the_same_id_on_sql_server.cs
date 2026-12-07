// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.given;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.when_creating;

[Collection(SqlServerCollection.Name)]
public class a_different_application_with_the_same_id_on_sql_server(SqlServerFixture fixture) : an_existing_application_on_sql_server(fixture)
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _storage.Create(ApplicationFromAddedEvent($"{_original.ClientSecret.Value}:different")));

    [Fact] void should_surface_the_sql_server_primary_key_violation()
    {
        var number = ((_error as DbUpdateException)?.InnerException as SqlException)?.Number;
        number.ShouldEqual(2627);
    }

    [Fact] Task should_keep_only_the_original_application() => AssertOnlyOriginalApplicationRemains();
}
