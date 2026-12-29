// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_another_writer_changes_the_row_between_read_and_save_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Fact]
    public async Task should_keep_both_changes_when_guarded()
    {
        await Arrange("Europe/Oslo");
        await Apply(At(Summer), 1, Set("count", 1));
        var interfered = false;
        _capture.BeforeCommand(
            command => command.StartsWith("UPDATE time_keys", StringComparison.Ordinal),
            async _ =>
            {
                await Execute("""UPDATE time_keys SET "joinId" = 'other', "__lastHandledEventSequenceNumber" = 2""");
                interfered = true;
            });

        await Apply(At(Summer), 3, SinkWriteMode.GuardedUpsert, Set("count", 3));

        interfered.ShouldBeTrue();
        (await Stored()).ShouldEqual("3:other:0");
    }
}
