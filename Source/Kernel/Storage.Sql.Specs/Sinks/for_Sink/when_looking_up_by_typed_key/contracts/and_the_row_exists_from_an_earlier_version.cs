// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.contracts;

public abstract class and_the_row_exists_from_an_earlier_version<THarness> : a_sink_with_a_typed_key<THarness>
    where THarness : ISqlSinkHarness, new()
{
    [Theory]
    [MemberData(nameof(TypedKeys.All), MemberType = typeof(TypedKeys))]
    public async Task should_find_and_update_the_stored_row(string keyType)
    {
        var key = TypedKeys.For(keyType);
        Arrange(key.Schema);
        await Write(key.Second, 1);
        await using (var context = OpenInspectionContext())
        {
            var insert = $"INSERT INTO typed_keys (id, count) VALUES ({StoredKeys.Literal(keyType, context.Database.GetDatabaseType() != DatabaseType.PostgreSql)}, 7)";
            await context.Database.ExecuteSqlRawAsync(insert);
        }

        (await Count(key.First)).ShouldEqual(7);
        await Write(key.First, 8, 2);

        (await Count(key.First)).ShouldEqual(8);
        (await Rows()).ShouldEqual(2);
    }
}
