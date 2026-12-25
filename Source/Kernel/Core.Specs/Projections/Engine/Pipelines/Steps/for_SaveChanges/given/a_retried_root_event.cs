// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.given;

/// <summary>
/// A root that counts its events, over the real in-memory sink, where one chosen write fails once.
/// </summary>
public class a_retried_root_event : for_ResolveFutures.given.deferred_child_events
{
    protected IChangesetStorage _changesetStorage;
    protected bool _failNextPendingWrite;
    protected Key _rootKey;
    protected long _countAfterFailure;
    protected Exception _failure;
    SaveChanges _saveWithFailures;

    protected virtual bool CountChildEvents => false;

    protected override FromEveryDefinition RootEveryEvent => new(new Dictionary<PropertyPath, string> { ["count"] = "$count" }, CountChildEvents);

    void Establish()
    {
        _changesetStorage = Substitute.For<IChangesetStorage>();
        ISink stored = _sink;
        var sink = Substitute.For<ISink>();
        sink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(call => stored.ApplyChangesWithResult(call.ArgAt<Key>(0), call.ArgAt<IChangeset<AppendedEvent, ExpandoObject>>(1), call.ArgAt<EventSequenceNumber>(2), call.ArgAt<SinkWriteMode>(3)));
        sink.ApplyChangesImmediately(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(call =>
            {
                if (_failNextPendingWrite)
                {
                    _failNextPendingWrite = false;
                    return Task.FromException<IEnumerable<FailedPartition>>(new IOException("The pending write failed"));
                }

                return stored.ApplyChangesImmediately(call.ArgAt<Key>(0), call.ArgAt<IChangeset<AppendedEvent, ExpandoObject>>(1), call.ArgAt<EventSequenceNumber>(2), call.ArgAt<SinkWriteMode>(3));
            });
        _saveWithFailures = new SaveChanges(_futures, sink, _changesetStorage, false, NullLogger<SaveChanges>.Instance);
    }

    protected async Task Deliver(AppendedEvent @event)
    {
        var context = await Process(@event, save: false);
        await _saveWithFailures.Perform(_projection, context);
        _rootKey = context.Key;
    }

    protected async Task DeliverUntilItSucceeds(AppendedEvent @event)
    {
        _failure = await Catch.Exception(() => Deliver(@event));
        _countAfterFailure = await StoredCount();
        await Deliver(@event);
    }

    protected async Task<long> StoredCount()
    {
        var root = (IDictionary<string, object?>?)await _sink.FindOrDefault("root");
        return root?.TryGetValue("count", out var count) == true ? (long)(count ?? 0L) : 0L;
    }
}
