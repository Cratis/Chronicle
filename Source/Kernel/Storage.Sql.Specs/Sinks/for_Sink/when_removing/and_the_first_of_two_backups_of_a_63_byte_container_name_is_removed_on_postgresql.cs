// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_removing;

[Collection(PostgreSqlCollection.Name)]
public class and_the_first_of_two_backups_of_a_63_byte_container_name_is_removed_on_postgresql(PostgreSqlFixture fixture) : and_the_first_of_two_backups_of_a_long_container_name_is_removed(fixture)
{
    protected override int Length => 63;
}
