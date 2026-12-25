// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.contracts;

public abstract class and_the_key_has_another_type_than_the_column<THarness> : a_sink_with_a_typed_key<THarness>
    where THarness : ISqlSinkHarness, new()
{
    [Theory]
    [MemberData(nameof(TypedKeys.OfAnotherTypeThanTheColumn), MemberType = typeof(TypedKeys))]
    public async Task should_find_update_and_remove_the_one_row(string keyType)
    {
        var key = TypedKeys.For(keyType);
        Arrange(key.Schema);

        await Write(key.First, 1);
        await Write(key.Second, 5);
        await Write(key.First, 2, 2);

        (await Rows()).ShouldEqual(2);
        (await Count(key.First)).ShouldEqual(2);
        (await Count(key.Second)).ShouldEqual(5);

        await Remove(key.First, 3);

        (await Rows()).ShouldEqual(1);
        (await Count(key.First)).ShouldBeNull();
    }
}
