// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_reading;

public class and_released_redaction_left_hashes : given.an_event_with_revision_history
{
    async Task Establish()
    {
        await using var context = CreateContext();
        await context.Events.ExecuteUpdateAsync(setters => setters.SetProperty(_ => _.Type, GlobalEventTypes.Redaction).SetProperty(_ => _.Content, "{\"1\":{}}"));
    }

    async Task Because() => await Read();

    [Fact] void should_report_no_event_hash() => _read.Context.Hash.ShouldEqual(EventHash.NotSet);
    [Fact] void should_report_no_generational_hashes() => _read.GenerationalHashes.Count.ShouldEqual(0);
}
