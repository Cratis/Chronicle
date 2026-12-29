// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_opening_an_event_sequence_table;

public class and_its_index_is_still_being_built : given.a_sqlite_database
{
    readonly given.HeldIndexBuildLogger _logger = new();
    bool _completedWhileBuilding;
    bool _completedAfterBuilding;

    async Task Because()
    {
        await using var services = new ServiceCollection()
            .AddSingleton<ILogger<EventSequenceMigrator>>(_logger)
            .BuildServiceProvider();
        var database = CreateDatabase(services, _connectionString);
        try
        {
            // The substituted migrator creates no table, so the build logs that the index is unavailable and is held there.
            await using (await database.EventSequenceTable("store", "namespace", "events"))
            {
            }

            await _logger.Reached.WaitAsync(Deadline);
            _completedWhileBuilding = database.IndexBuildCompletion.IsCompleted;
        }
        finally
        {
            _logger.Release();
        }

        var completion = database.IndexBuildCompletion;
        await completion.WaitAsync(Deadline);
        _completedAfterBuilding = completion.IsCompletedSuccessfully;
    }

    [Fact] void should_not_report_completion_while_the_index_is_being_built() => _completedWhileBuilding.ShouldBeFalse();
    [Fact] void should_report_completion_when_the_build_has_ended() => _completedAfterBuilding.ShouldBeTrue();
}
