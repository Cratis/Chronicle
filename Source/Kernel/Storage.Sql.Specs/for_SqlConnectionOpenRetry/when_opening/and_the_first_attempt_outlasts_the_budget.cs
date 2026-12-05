// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_opening;

public class and_the_first_attempt_outlasts_the_budget : Specification
{
    Exception? _error;

    async Task Because()
    {
        var time = new a_manual_time_provider();
        var open = SqlConnectionOpenRetry.Open(an_open_that_never_completes.Until, time);
        time.Advance(SqlConnectionOpenRetry.Budget);
        _error = await Catch.Exception(() => open.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System));
    }

    [Fact] void should_surface_a_timeout_without_a_provider_failure() => (_error is TimeoutException { InnerException: OperationCanceledException }).ShouldBeTrue();
}
