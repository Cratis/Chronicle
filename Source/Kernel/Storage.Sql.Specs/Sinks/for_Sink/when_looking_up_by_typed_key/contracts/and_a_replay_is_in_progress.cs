// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.contracts;

public abstract class and_a_replay_is_in_progress<THarness> : a_sink_with_a_typed_key<THarness>
    where THarness : ISqlSinkHarness, new()
{
    [Theory]
    [MemberData(nameof(TypedKeys.All), MemberType = typeof(TypedKeys))]
    public async Task should_find_the_instance_after_the_replay_ends(string keyType)
    {
        var key = TypedKeys.For(keyType);
        Arrange(key.Schema);
        await _sink.BeginReplay(ReplayContext());

        await Write(key.First, 1, 1);
        await Write(key.First, 2, 2);
        await _sink.EndReplay(ReplayContext());

        (await PrimaryCount(key.First)).ShouldEqual(2);
        (await Rows()).ShouldEqual(1);
    }
}
