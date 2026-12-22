// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Reflection;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.UniqueConstraints;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_ensuring_a_schema;

public class and_the_caller_cancels : Specification
{
    const string SqlServerConnectionString = "Server=unused;Database=chronicle";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_cancel_the_pending_open_after_one_attempt(bool verify)
    {
        var connectionState = ConnectionState.Open;
        using var cancellation = new CancellationTokenSource();
        var opening = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var interceptor = new an_intercepted_open(async (_, token) =>
        {
            opening.TrySetResult();
            await an_open_that_never_completes.Until(token);
            return InterceptionResult.Suppress();
        });

        var ensuring = EnsureSchema(cancellation.Token);
        await opening.Task.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System);
        await cancellation.CancelAsync();
        var error = await Catch.Exception(() => ensuring.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System));

        (error is OperationCanceledException).ShouldBeTrue();
        interceptor.Attempts.ShouldEqual(1);
        connectionState.ShouldEqual(ConnectionState.Closed);

        // The operation owns the context so a timed-out observation cannot dispose it while it is still in use.
        async Task EnsureSchema(CancellationToken cancellationToken)
        {
            await using var services = new ServiceCollection().BuildServiceProvider();
            var options = new ChronicleOptions
            {
                Storage = new() { Type = StorageType.MsSql, ConnectionDetails = SqlServerConnectionString }
            };
            var database = new Database(
                services,
                Options.Create(options),
                Substitute.For<IEventSequenceMigrator>(),
                Substitute.For<IUniqueConstraintMigrator>(),
                Substitute.For<IReadModelMigrator>());
            var ensureSchema = typeof(Database).GetMethod("EnsureSchema", BindingFlags.Instance | BindingFlags.NonPublic)!
                .CreateDelegate<Func<DbContext, SqlTarget, DatabaseType, bool, TimeSpan, CancellationToken, Task>>(database);
            var contextOptions = new DbContextOptionsBuilder().UseSqlServer(SqlServerConnectionString).AddInterceptors(interceptor).WithoutServiceProviderCaching().Options;
            await using var context = new DbContext(contextOptions);
            try
            {
                await ensureSchema(context, new SqlTarget(SqlServerConnectionString, "tenant", null), DatabaseType.SqlServer, verify, verify ? TimeSpan.Zero : SqlConnectionOpenRetry.ProvisionedDatabaseGrace, cancellationToken);
            }
            finally
            {
                connectionState = context.Database.GetDbConnection().State;
            }
        }
    }
}
