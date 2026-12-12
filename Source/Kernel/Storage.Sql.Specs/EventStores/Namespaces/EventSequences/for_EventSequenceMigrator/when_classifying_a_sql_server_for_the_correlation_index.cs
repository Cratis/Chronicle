// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceMigrator;

public class when_classifying_a_sql_server_for_the_correlation_index
{
    [Theory]
    [InlineData(2, 16, EventSequenceMigrator.SqlServerIndexBuild.Offline)] // Standard
    [InlineData(4, 16, EventSequenceMigrator.SqlServerIndexBuild.Offline)] // Express
    [InlineData(3, 15, EventSequenceMigrator.SqlServerIndexBuild.Online)] // Enterprise or Developer before 2022
    [InlineData(3, 16, EventSequenceMigrator.SqlServerIndexBuild.OnlineLowPriority)]
    [InlineData(5, 12, EventSequenceMigrator.SqlServerIndexBuild.OnlineLowPriority)] // Azure SQL Database
    [InlineData(8, 16, EventSequenceMigrator.SqlServerIndexBuild.OnlineLowPriority)] // Managed Instance
    void should_choose_the_build_the_edition_supports(int engineEdition, int majorVersion, EventSequenceMigrator.SqlServerIndexBuild expected) =>
        EventSequenceMigrator.ClassifySqlServer(engineEdition, majorVersion).ShouldEqual(expected);
}
