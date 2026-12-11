// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_SqlServerCorrelation;

public class when_translating_a_correlation_query : Specification
{
    string _sqlServer = string.Empty;
    string _sqlServerLong = string.Empty;
    string _sqlServerSurrogate = string.Empty;
    string _sqlite = string.Empty;

    void Because()
    {
        var correlationId = Guid.NewGuid().ToString();
        using var sqlServer = Context(builder => builder.UseSqlServer("Server=.;Database=x"));
        using var sqlite = Context(builder => builder.UseSqlite("Data Source=:memory:"));
        _sqlServer = sqlServer.Events.WhereCorrelation(sqlServer, correlationId).ToQueryString();
        _sqlServerLong = sqlServer.Events.WhereCorrelation(sqlServer, new string('a', 70)).ToQueryString();
        _sqlServerSurrogate = sqlServer.Events.WhereCorrelation(sqlServer, "id-\U0001F600").ToQueryString();
        _sqlite = sqlite.Events.WhereCorrelation(sqlite, correlationId).ToQueryString();
    }

    [Fact] void should_compare_the_indexable_cast_of_the_column_on_sql_server() => _sqlServer.ShouldContain("CAST([e].[CorrelationId] AS nvarchar(64)) = CAST(@");
    [Fact] void should_still_compare_the_stored_value_exactly_on_sql_server() => _sqlServer.ShouldContain("[e].[CorrelationId] = ");
    [Fact] void should_not_name_the_computed_column() => _sqlServer.ShouldNotContain("CorrelationIdKey");
    [Fact] void should_cast_the_search_value_on_the_server() => _sqlServer.ShouldContain("= CAST(@");
    [Fact] void should_not_truncate_the_search_value_on_the_client() => _sqlServerLong.ShouldContain(new string('a', 70));
    [Fact] void should_use_only_the_exact_comparison_for_a_value_with_a_surrogate_pair() => _sqlServerSurrogate.ShouldNotContain("CAST");
    [Fact] void should_keep_the_plain_comparison_on_other_providers() => _sqlite.ShouldNotContain("CAST");

    static EventSequenceDbContext Context(Action<DbContextOptionsBuilder<EventSequenceDbContext>> configure)
    {
        var builder = new DbContextOptionsBuilder<EventSequenceDbContext>().AddConceptAsSupport().WithoutServiceProviderCaching();
        configure(builder);
        return new(builder.Options, "events", Substitute.For<IEventSequenceMigrator>());
    }
}
