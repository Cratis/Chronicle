// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes.for_server_EventTypesStorage;

[Collection(SqlServerCollection.Name)]
public class when_registering_a_soft_hyphen_alias_in_a_batch_on_sql_server(SqlServerFixture fixture) : when_registering_a_soft_hyphen_alias_on_sql_server(fixture)
{
    protected override Task RegisterAlias(EventTypeId alias) => RegisterBatch(_chain with
    {
        Id = alias,
        Owner = EventTypeOwner.Server,
        Generations = [_chain.Generations.First()],
        Migrations = []
    });
}
