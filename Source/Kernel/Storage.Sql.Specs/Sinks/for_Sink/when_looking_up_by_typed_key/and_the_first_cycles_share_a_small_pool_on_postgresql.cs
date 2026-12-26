// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_the_first_cycles_share_a_small_pool_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    readonly FirstCycleOpens _opens = new();
    string _stored;

    async Task Establish()
    {
        await Arrange(null, ";Timezone=UTC;Maximum Pool Size=2;Timeout=15", interceptors: [_opens]);
        await Apply(At(Summer), 1, Set("count", 0));
        _opens.Armed = true;
    }

    async Task Because()
    {
        var winter = At(Winter);
        await Task.WhenAll(
            Apply(winter, 2, Set("count", 1), KeyedJoin()),
            Apply(winter.AddDays(1), 3, Set("count", 2), KeyedJoin()),
            Apply(winter.AddDays(2), 4, Set("count", 3), KeyedJoin()));
        _stored = await Stored();
    }

    [Fact] public void should_apply_all_cycles() => _stored.ShouldEqual("1:0;2:0;3:0;0:0");

    static Joined KeyedJoin() => Join("count", 5) with { HasKeyedFrom = true };

    class FirstCycleOpens : DbConnectionInterceptor
    {
        readonly TaskCompletionSource _bothOpened = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int _opened;

        public bool Armed { get; set; }

        public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            if (!Armed)
            {
                return Task.CompletedTask;
            }

            // The first two cycle scopes must both hold a pooled connection before either can ensure the receipts.
            switch (Interlocked.Increment(ref _opened))
            {
                case 1:
                    return _bothOpened.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
                case 2:
                    _bothOpened.SetResult();
                    break;
            }

            return Task.CompletedTask;
        }
    }
}
