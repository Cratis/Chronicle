// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Projections;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage.when_getting_the_stored_subject;

public class without_an_event_context : given.a_storage_with_a_personal_future
{
    StoredFutureSubject? _subject;

    async Task Establish()
    {
        var id = _future.Id.Value.ToString();
        await using var context = CreateContext();
        await context.ProjectionFutures.Where(_ => _.Id == id).ExecuteUpdateAsync(_ => _.SetProperty(row => row.EventContextJson, (string?)null));
    }

    async Task Because() => _subject = await _storage.GetStoredSubject(_projectionId, _future.Id);

    [Fact] void should_report_that_the_context_is_missing() => _subject.ShouldEqual(new StoredFutureSubject(null, Source, false));
}
