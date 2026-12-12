// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceMigrator;

public class when_naming_correlation_indexes
{
    [Fact]
    void should_fit_postgresql_identifiers_without_colliding_for_multibyte_table_names()
    {
        var prefix = new string('é', 26);
        var first = EventSequenceMigrator.CorrelationIndexName(prefix + "-a");
        var second = EventSequenceMigrator.CorrelationIndexName(prefix + "-b");

        (Encoding.UTF8.GetByteCount(first) <= 63).ShouldBeTrue();
        (Encoding.UTF8.GetByteCount(second) <= 63).ShouldBeTrue();
        first.ShouldNotEqual(second);
        EventSequenceMigrator.CorrelationIndexName(prefix + "-a").ShouldEqual(first);
    }
}
