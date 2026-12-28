// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.contracts;

public abstract class and_two_event_sources_are_applied_exactly_once<THarness> : a_sink_with_a_typed_key<THarness>
    where THarness : ISqlSinkHarness, new()
{
    [Fact]
    public async Task should_keep_the_change_of_both_rows()
    {
        var key = TypedKeys.For("time");
        Arrange(key.Schema);

        await Write(key.First, 1, 10, SinkWriteMode.ExactlyOnce);
        await Write(key.Second, 2, 5, SinkWriteMode.ExactlyOnce);

        (await Count(key.First)).ShouldEqual(1);
        (await Count(key.Second)).ShouldEqual(2);
    }
}
