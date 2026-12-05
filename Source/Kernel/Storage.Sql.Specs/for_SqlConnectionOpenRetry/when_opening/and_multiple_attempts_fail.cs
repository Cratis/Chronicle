// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_opening;

public class and_multiple_attempts_fail : Specification
{
    readonly a_manual_time_provider _time = new();
    int _attempts;

    async Task Because()
    {
        var opening = SqlConnectionOpenRetry.Open(_ => ++_attempts < 7 ? Task.FromException(new TimeoutException()) : Task.CompletedTask, _time);
        for (var index = 0; index < 6; index++)
        {
            await _time.WaitForTimers(index + 2);
            _time.Advance(_time.RequestedDelays[index + 1]);
        }

        await opening.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System);
    }

    [Fact] void should_cap_exponential_backoff_at_eight_seconds() =>
        _time.RequestedDelays.Skip(1).ShouldEqual(new[] { 1, 2, 4, 8, 8, 8 }.Select(seconds => TimeSpan.FromSeconds(seconds)));
}
