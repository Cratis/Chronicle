// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage.given;

public class a_storage_with_a_personal_future : a_futures_storage
{
    protected const string Person = "fictional-person";
    protected const string Source = "fictional-source";
    protected static readonly ProjectionId _projectionId = "projection";
    protected static readonly EventSequenceId _eventSequenceId = "fictional-inbox";
    protected static readonly DateTimeOffset _created = DateTimeOffset.Parse("2026-05-12T14:00:00Z");
    protected static readonly DateTimeOffset _parkedAt = DateTimeOffset.Parse("2026-05-14T09:00:00Z");
    protected static readonly DateTimeOffset _later = DateTimeOffset.Parse("2026-05-16T09:00:00Z");

    protected static ProjectionFuture CreateFuture(ulong sequenceNumber) => PersonalFuture.Create(_projectionId, sequenceNumber, Person, Source, _created);

    protected static ProjectionFuture ReferenceTo(ProjectionFuture future) => PersonalFuture.ReferenceTo(future, _eventSequenceId, _later);

    protected async Task<string> Raw(ProjectionFutureId id)
    {
        var rowId = id.Value.ToString();
        await using var context = CreateContext();
        var row = await context.ProjectionFutures.SingleAsync(_ => _.Id == rowId);
        return string.Concat(context.Entry(row).Properties.Select(_ => $"{_.Metadata.Name}={_.CurrentValue};"));
    }

    async Task Establish()
    {
        _future = CreateFuture(10);
        await _storage.Save(_projectionId, _future);
    }
}
