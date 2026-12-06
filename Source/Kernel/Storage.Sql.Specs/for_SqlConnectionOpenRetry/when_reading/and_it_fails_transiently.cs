// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_reading;

public class and_it_fails_transiently : Specification
{
    readonly a_manual_time_provider _time = new();
    int _attempts;
    string? _result;

    async Task Because()
    {
        var read = SqlConnectionOpenRetry.Read(Read, _time);
        await _time.WaitForTimers(2);
        _time.Advance(TimeSpan.FromSeconds(1));
        _result = await read.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System);
    }

    [Fact] void should_return_the_result_of_the_successful_attempt() => _result.ShouldEqual("rows");
    [Fact] void should_read_again_after_the_transient_failure() => _attempts.ShouldEqual(2);

    Task<string> Read(CancellationToken cancellationToken) =>
        ++_attempts == 1 ? Task.FromException<string>(a_sql_server_error.WithNumbers(-2)) : Task.FromResult("rows");
}
