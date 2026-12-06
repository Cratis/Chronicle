// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Data.Common;
using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_opening;

public class an_ef_connection : Specification
{
    const string SqlServerConnectionString = "Server=unused;Database=chronicle";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_retry_a_transient_failure_and_return_a_successful_open(bool cancelDuringSuccessfulOpen)
    {
        using var cancellation = new CancellationTokenSource();
        var failure = a_sql_server_error.WithNumbers(-2);
        var interceptor = new intercept_open(attempt =>
        {
            if (attempt == 1)
            {
                throw failure;
            }

            if (cancelDuringSuccessfulOpen)
            {
                cancellation.Cancel();
            }

            return InterceptionResult.Suppress();
        });
        var options = new DbContextOptionsBuilder().UseSqlServer(SqlServerConnectionString).AddInterceptors(interceptor).WithoutServiceProviderCaching().Options;
        await using var context = new DbContext(options);
        var time = new a_manual_time_provider();

        var open = SqlConnectionOpenRetry.Open(context.Database, time, cancellation.Token);
        await time.WaitForTimers(2);
        context.Database.GetDbConnection().State.ShouldEqual(ConnectionState.Closed);
        time.Advance(TimeSpan.FromSeconds(1));
        await open.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System);
        await context.Database.CloseConnectionAsync();

        interceptor.Attempts.ShouldEqual(2);
    }

    [Theory]
    [InlineData(18456, false)]
    [InlineData(229, false)]
    [InlineData(4060, false)]
    [InlineData(-2, true)]
    async Task should_surface_the_failure_after_one_open(int errorNumber, bool useSqlite)
    {
        var failure = a_sql_server_error.WithNumbers(errorNumber);
        var interceptor = new intercept_open(_ => throw failure);
        var builder = new DbContextOptionsBuilder().AddInterceptors(interceptor).WithoutServiceProviderCaching();
        if (useSqlite)
        {
            builder.UseSqlite("Data Source=:memory:");
        }
        else
        {
            builder.UseSqlServer(SqlServerConnectionString);
        }

        await using var context = new DbContext(builder.Options);
        var open = SqlConnectionOpenRetry.Open(context.Database, new a_manual_time_provider());

        open.IsFaulted.ShouldBeTrue();
        var error = await Catch.Exception(() => open);
        var providerError = error is InvalidOperationException { InnerException: { } inner } ? inner : error;
        ReferenceEquals(providerError, failure).ShouldBeTrue();
        interceptor.Attempts.ShouldEqual(1);
    }

    sealed class intercept_open(Func<int, InterceptionResult> open) : DbConnectionInterceptor
    {
        public int Attempts { get; private set; }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection,
            ConnectionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(open(++Attempts));
    }
}
