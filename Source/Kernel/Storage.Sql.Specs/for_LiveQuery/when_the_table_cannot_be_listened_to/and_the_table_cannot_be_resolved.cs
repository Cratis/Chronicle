// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.Sql.for_LiveQuery.when_the_table_cannot_be_listened_to;

/// <summary>
/// A live query that cannot find a table to listen on, for another provider or an unreachable listener, polls as it always did.
/// </summary>
public class and_the_table_cannot_be_resolved : given.a_live_query
{
    void Establish()
    {
        _script.Enqueue(() => [1]);
        _script.Enqueue(() => [2]);
    }

    async Task Because()
    {
        var push = new LiveQueryPush(
            new LiveQueryPushOptions(TimeSpan.FromMinutes(5), TimeSpan.FromMilliseconds(20)),
            () => Task.FromException<WatchedTable?>(new InvalidOperationException("No table")),
            NullLoggerFactory.Instance);

        _subscription = LiveQuery.Observe<int, int>(
            Query,
            Interval,
            null,
            nameof(and_the_table_cannot_be_resolved),
            new LiveQueryDiagnostics(_logger, SqlStorageTelemetry.Legacy),
            _time,
            rows => rows,
            push).Subscribe(result => _emissions.Add(result.ToArray()));

        await _time.WaitForTimers(1);
        _time.Advance(Interval);
        await _time.WaitForTimers(2);
    }

    [Fact] void should_emit_the_first_snapshot() => _emissions[0].ShouldEqual([1]);
    [Fact] void should_keep_polling_on_the_polling_interval() => _emissions[^1].ShouldEqual([2]);
}
