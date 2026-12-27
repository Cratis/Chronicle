// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_bulk_write_is_refused_for_its_time_format;

public class and_the_window_is_flushed : given.a_sink_with_a_refused_bulk_write
{
    Exception? _error;

    async Task Because()
    {
        await QueueOperations();
        await _sink.FlushBulk().WaitAsync(TimeSpan.FromSeconds(10));
        _error = await Catch.Exception(async () => await _sink.FlushBulk());
    }

    [Fact] void should_not_certify_the_window() => _error.ShouldBeOfExactType<BulkWindowHasFailedWrites>();
}
