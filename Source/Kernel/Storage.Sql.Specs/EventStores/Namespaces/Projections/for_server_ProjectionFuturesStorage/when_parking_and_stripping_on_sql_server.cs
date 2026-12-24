// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_server_ProjectionFuturesStorage;

[Trait("Category", "Container")]
[Collection(SqlServerCollection.Name)]
public class when_parking_and_stripping_on_sql_server(SqlServerFixture fixture)
    : when_parking_and_stripping(fixture.CreateDatabase, fixture.DropDatabase, (builder, connection) => builder.UseSqlServer(connection));
