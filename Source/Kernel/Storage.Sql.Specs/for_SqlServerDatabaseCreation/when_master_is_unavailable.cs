// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Microsoft.Data.SqlClient;

namespace Cratis.Chronicle.Storage.Sql.for_SqlServerDatabaseCreation;

public class when_master_is_unavailable : Specification
{
    [Fact]
    async Task should_provision_without_the_lock_when_only_a_later_error_identifies_master_as_unavailable()
    {
        var failingOpen = new fail_open(a_sql_server_error.WithNumbers(-2, 4060));
        var lockStates = new List<bool>();

        await SqlServerDatabaseCreation.RunWithLock(
            "Server=unused;Database=chronicle",
            connection =>
            {
                var sqlConnection = (SqlConnection)connection;
                sqlConnection.Database.ShouldEqual("master");
                sqlConnection.RetryLogicProvider = failingOpen;
                return Task.CompletedTask;
            },
            locked =>
            {
                lockStates.Add(locked);
                return Task.CompletedTask;
            });

        failingOpen.Attempts.ShouldEqual(1);
        lockStates.Single().ShouldBeFalse();
    }

    sealed class fail_open(SqlException failure) : SqlRetryLogicBaseProvider
    {
        public int Attempts { get; private set; }

        public override TResult Execute<TResult>(object sender, Func<TResult> function) => function();

        public override Task<TResult> ExecuteAsync<TResult>(object sender, Func<Task<TResult>> function, CancellationToken cancellationToken = default) => function();

        public override Task ExecuteAsync(object sender, Func<Task> function, CancellationToken cancellationToken = default)
        {
            Attempts++;
            return Task.FromException(failure);
        }
    }
}
