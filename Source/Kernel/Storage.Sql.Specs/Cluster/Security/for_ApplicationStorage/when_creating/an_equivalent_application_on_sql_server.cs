// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.given;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.when_creating;

[Collection(SqlServerCollection.Name)]
public class an_equivalent_application_on_sql_server(SqlServerFixture fixture) : an_existing_application_on_sql_server(fixture)
{
    async Task Because() => await _storage.Create(ApplicationFromAddedEvent(_original.ClientSecret));

    [Fact] Task should_keep_only_the_original_application() => AssertOnlyOriginalApplicationRemains();
}
