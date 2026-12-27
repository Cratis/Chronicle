// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.contracts;

public abstract class and_the_key_is_given_as_text<THarness> : a_sink_with_a_typed_key<THarness>
    where THarness : ISqlSinkHarness, new()
{
    [Theory]
    [MemberData(nameof(TypedKeys.All), MemberType = typeof(TypedKeys))]
    public async Task should_find_the_same_instance_both_ways(string keyType)
    {
        var key = TypedKeys.For(keyType);
        Arrange(key.Schema);

        await Write(key.First, 1);
        await Write(TypedKeys.TextOf(key.Second), 2);

        (await Count(TypedKeys.TextOf(key.First))).ShouldEqual(1);
        (await Count(key.Second)).ShouldEqual(2);
    }
}
