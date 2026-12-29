// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending;

[Collection(PostgreSqlCollection.Name)]
public class a_tagged_event_and_another_writer_takes_the_number_on_postgresql(PostgreSqlFixture fixture) : given.a_server_storage_with_schedules(fixture.CreateDatabase, fixture.DropDatabase)
{
    static readonly NamedTag _tag = new(new TagName("audience"), "some-audience");
    given.CompetingWriter _competing;
    DuplicateEventSequenceNumber? _taken;

    protected override IEnumerable<IInterceptor> Interceptors => [_competing ??= new(() => AppendOne(_tag))];

    async Task Because() => (await AppendOne(_tag)).TryGetError(out _taken);

    [Fact] void should_report_the_next_available_sequence_number() => _taken!.NextAvailableSequenceNumber.ShouldEqual((EventSequenceNumber)1UL);
    [Fact] async Task should_keep_only_the_event_of_the_other_writer() => (await CountEvents()).ShouldEqual(1);
}
