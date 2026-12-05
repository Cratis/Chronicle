// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage.given;

public class a_storage_with_two_futures : a_futures_storage
{
    protected static readonly DateTimeOffset _parkedAt = DateTimeOffset.Parse("2026-05-14T09:00:00Z");
    protected ProjectionFuture _second;

    async Task Establish()
    {
        dynamic content = new ExpandoObject();
        content.name = "payload-of-the-first";
        _future = _future with { Event = _future.Event with { Content = content } };
        _second = _future with
        {
            Id = ProjectionFutureId.New(),
            Event = _future.Event with { Context = _future.Event.Context with { SequenceNumber = 43 } }
        };
        await _storage.Save(_future.ProjectionId, _future);
        await _storage.Save(_future.ProjectionId, _second);
    }

    protected ProjectionFuturesStorage Reload() => new(_eventStore, _namespace, _database, _options);
}
