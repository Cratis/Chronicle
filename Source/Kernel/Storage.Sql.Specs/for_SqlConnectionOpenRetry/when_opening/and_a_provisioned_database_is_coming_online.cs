// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_opening;

public class and_a_provisioned_database_is_coming_online : Specification
{
    [Fact]
    async Task should_open_once_the_database_accepts_the_login()
    {
        var failure = a_sql_server_error.WithNumbers(4060);
        var time = new a_manual_time_provider();
        var attempts = 0;

        var open = SqlConnectionOpenRetry.Open(
            _ => ++attempts == 1 ? Task.FromException(failure) : Task.CompletedTask,
            SqlConnectionOpenRetry.ProvisionedDatabaseGrace,
            time);
        await time.WaitForTimers(2);
        open.IsCompleted.ShouldBeFalse();
        time.Advance(TimeSpan.FromSeconds(1));
        await open.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System);

        attempts.ShouldEqual(2);
    }

    [Fact]
    async Task should_surface_the_failure_once_the_grace_has_passed()
    {
        var failure = a_sql_server_error.WithNumbers(4060);
        var time = new a_manual_time_provider();
        var attempts = 0;

        var open = SqlConnectionOpenRetry.Open(
            _ =>
            {
                attempts++;
                return Task.FromException(failure);
            },
            SqlConnectionOpenRetry.ProvisionedDatabaseGrace,
            time);

        // Attempts at 0, 1, 3, 7, 15 and 23 s fall inside the 30 s grace; the attempt at 31 s does not.
        for (var index = 0; index < 6; index++)
        {
            await time.WaitForTimers(index + 2);
            time.Advance(time.RequestedDelays[index + 1]);
        }

        var error = await Catch.Exception(() => open.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System));
        ReferenceEquals(error, failure).ShouldBeTrue();
        attempts.ShouldEqual(7);
    }

    [Theory]
    [InlineData(new[] { 18456 })]
    [InlineData(new[] { 4060, 18456 })]
    async Task should_still_refuse_a_login_failure_without_retrying(int[] numbers)
    {
        var failure = a_sql_server_error.WithNumbers(numbers);
        var time = new a_manual_time_provider();
        var attempts = 0;

        var open = SqlConnectionOpenRetry.Open(
            _ =>
            {
                attempts++;
                return Task.FromException(failure);
            },
            SqlConnectionOpenRetry.ProvisionedDatabaseGrace,
            time);

        // The clock never advances, so a scheduled retry would leave the open pending.
        open.IsCompleted.ShouldBeTrue();
        var error = await Catch.Exception(() => open);
        ReferenceEquals(error, failure).ShouldBeTrue();
        attempts.ShouldEqual(1);
    }
}
