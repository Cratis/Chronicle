// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Projections.for_ProjectionFuturesStorage.given;

public class a_storage_with_two_futures : Specification
{
    protected static readonly DateTimeOffset _created = DateTimeOffset.Parse("2026-05-12T14:00:00Z");
    protected static readonly DateTimeOffset _parkedAt = DateTimeOffset.Parse("2026-05-14T09:00:00Z");
    protected static readonly ProjectionId _projectionId = "projection";
    protected ProjectionFuturesStorage _storage;
    protected ProjectionFuture _first;
    protected ProjectionFuture _second;

    async Task Establish()
    {
        _storage = new();
        _first = CreateFuture(10);
        _second = CreateFuture(20);
        await _storage.Save(_projectionId, _first);
        await _storage.Save(_projectionId, _second);
    }

    protected static ProjectionFuture CreateFuture(ulong sequenceNumber)
    {
        dynamic content = new ExpandoObject();
        content.name = "child";
        return new(
            ProjectionFutureId.New(),
            _projectionId,
            new AppendedEvent(EventContext.Empty with { SequenceNumber = sequenceNumber, EventType = new("ChildCreated", 1) }, content),
            "parents",
            "children",
            "id",
            "id",
            new Key(42, ArrayIndexers.NoIndexers),
            _created);
    }
}
