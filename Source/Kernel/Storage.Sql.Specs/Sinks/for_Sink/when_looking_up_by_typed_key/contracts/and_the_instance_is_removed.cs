// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.contracts;

public abstract class and_the_instance_is_removed<THarness> : a_sink_with_a_typed_key<THarness>
    where THarness : ISqlSinkHarness, new()
{
    [Theory]
    [MemberData(nameof(TypedKeys.All), MemberType = typeof(TypedKeys))]
    public Task should_remove_only_that_instance(string keyType) => RemoveFirst(keyType, SinkWriteMode.Always);

    [Theory]
    [MemberData(nameof(TypedKeys.All), MemberType = typeof(TypedKeys))]
    public Task should_remove_only_that_instance_when_guarded(string keyType) => RemoveFirst(keyType, SinkWriteMode.GuardedUpsert);

    async Task RemoveFirst(string keyType, SinkWriteMode mode)
    {
        var key = TypedKeys.For(keyType);
        Arrange(key.Schema);
        await Write(key.First, 1);
        await Write(key.Second, 2);

        await Remove(key.First, 2, mode);

        (await Count(key.First)).ShouldBeNull();
        (await Count(key.Second)).ShouldEqual(2);
        (await Rows()).ShouldEqual(1);
    }
}
