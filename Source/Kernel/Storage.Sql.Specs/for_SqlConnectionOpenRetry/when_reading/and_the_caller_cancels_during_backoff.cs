// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_reading;

public class and_the_caller_cancels_during_backoff : Specification
{
    Exception? _error;
    int _attempts;

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        var time = new a_manual_time_provider();
        var read = SqlConnectionOpenRetry.Read(Read, time, cancellation.Token);
        await time.WaitForTimers(2);

        // The read must finish without advancing the clock to the first retry.
        await cancellation.CancelAsync();
        _error = await Catch.Exception(() => read.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System));

        Task<string> Read(CancellationToken cancellationToken)
        {
            _attempts++;
            return Task.FromException<string>(a_sql_server_error.WithNumbers(-2));
        }
    }

    [Fact] void should_report_cancellation_instead_of_the_previous_failure() => (_error is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_not_retry() => _attempts.ShouldEqual(1);
}
