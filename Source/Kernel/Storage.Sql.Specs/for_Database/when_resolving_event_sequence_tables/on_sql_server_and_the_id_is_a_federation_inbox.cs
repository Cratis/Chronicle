// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_resolving_event_sequence_tables;

[Collection(SqlServerCollection.Name)]
public class on_sql_server_and_the_id_is_a_federation_inbox(SqlServerFixture fixture) : given.a_sql_server_database(fixture)
{
    Exception _variant;
    Exception _exact;

    async Task Because()
    {
        _variant = await Catch.Exception(async () =>
        {
            await using var table = await Database.EventSequenceTable(Store, Namespace, "INBOX-remote-source");
        });
        _exact = await Catch.Exception(async () =>
        {
            await using var table = await Database.EventSequenceTable(Store, Namespace, "inbox-remote-source");
        });
    }

    [Fact] void should_refuse_the_variant_of_the_inbox_prefix() => _variant.ShouldBeOfExactType<ReservedEventSequenceName>();
    [Fact] void should_open_the_exact_federation_inbox() => _exact.ShouldBeNull();
}
