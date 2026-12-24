// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_server_ProjectionFuturesStorage;

[Trait("Category", "Container")]
[Collection(PostgreSqlCollection.Name)]
public class when_parking_and_stripping_on_postgresql(PostgreSqlFixture fixture)
    : when_parking_and_stripping(fixture.CreateDatabase, fixture.DropDatabase, (builder, connection) => builder.UseNpgsql(connection));
