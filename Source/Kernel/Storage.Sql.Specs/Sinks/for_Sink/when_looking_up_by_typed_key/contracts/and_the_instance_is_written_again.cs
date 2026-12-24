// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.contracts;

public abstract class and_the_instance_is_written_again<THarness> : a_sink_with_a_typed_key<THarness>
    where THarness : ISqlSinkHarness, new()
{
    [Theory]
    [MemberData(nameof(TypedKeys.All), MemberType = typeof(TypedKeys))]
    public Task should_update_the_one_row_when_applying_changes(string keyType) => WriteTwice(keyType, SinkWriteMode.Always);

    [Theory]
    [MemberData(nameof(TypedKeys.All), MemberType = typeof(TypedKeys))]
    public Task should_update_the_one_row_when_guarded(string keyType) => WriteTwice(keyType, SinkWriteMode.GuardedUpsert);

    [Theory]
    [MemberData(nameof(TypedKeys.All), MemberType = typeof(TypedKeys))]
    public Task should_update_the_one_row_when_applying_exactly_once(string keyType) => WriteTwice(keyType, SinkWriteMode.ExactlyOnce);

    async Task WriteTwice(string keyType, SinkWriteMode mode)
    {
        var key = TypedKeys.For(keyType);
        Arrange(key.Schema);

        await Write(key.First, 1, 1, mode);
        await Write(key.First, 2, 2, mode);

        (await Rows()).ShouldEqual(1);
        (await Count(key.First)).ShouldEqual(2);
    }
}
