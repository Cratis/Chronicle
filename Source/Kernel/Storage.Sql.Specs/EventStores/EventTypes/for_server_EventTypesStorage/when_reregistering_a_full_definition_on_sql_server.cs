// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes.for_server_EventTypesStorage;

[Collection(SqlServerCollection.Name)]
public class when_reregistering_a_full_definition_on_sql_server(SqlServerFixture fixture) : for_EventTypesStorage.when_reregistering_a_full_definition
{
    readonly given.ServerEventTypeDatabase _server = given.ServerEventTypeDatabase.SqlServer(fixture);

    protected override async Task CreateDatabase() => _options = await _server.Create();
    protected override Task DropDatabase() => _server.Drop();
}
