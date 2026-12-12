// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Branches.for_TableSuffixMigrationOperations;

public class when_rewriting_sql : Specification
{
    static readonly Dictionary<string, string> _identifiers = new()
    {
        ["ClosedStreams"] = "ClosedStreams~staging",
        ["PK_ClosedStreams"] = "PK_ClosedStreams~staging",
        ["ef_temp_ClosedStreams"] = "ef_temp_ClosedStreams~staging"
    };

    string _result;

    void Because() => _result = TableSuffixMigrationOperations.Rewrite(
        "ALTER TABLE [ClosedStreams] DROP CONSTRAINT [PK_ClosedStreams]; INSERT INTO \"ef_temp_ClosedStreams\" SELECT \"ClosedStreamId\" FROM \"ClosedStreams\";",
        _identifiers);

    [Fact] void should_rewrite_bracketed_tables_and_keys() => _result.ShouldContain("ALTER TABLE [ClosedStreams~staging] DROP CONSTRAINT [PK_ClosedStreams~staging]");
    [Fact] void should_rewrite_quoted_tables() => _result.ShouldContain("INSERT INTO \"ef_temp_ClosedStreams~staging\" SELECT \"ClosedStreamId\" FROM \"ClosedStreams~staging\"");
}
