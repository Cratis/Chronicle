// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately.given;

public class a_failing_write_queued_for_the_same_partition(MongoDBFixture fixture) : a_bulk_sink(fixture)
{
    async Task Establish()
    {
        await _sink.ApplyChanges(_queuedKey, Changes(0), 5UL);
        await _sink.FlushBulk();
        await RejectDuplicateCounts();
        await _sink.ApplyChanges(_queuedKey, Changes(1), 10UL, SinkWriteMode.OnlyWhenAdvancingWatermark);
    }

    protected Task<SinkWriteResult> WriteLaterEventImmediately()
    {
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), null!, new ExpandoObject());
        changeset.SetProperties([PropertyMappers.FromEventValueProvider("info.name", _ => "Later")], ArrayIndexers.NoIndexers);
        return _sink.ApplyChangesImmediatelyWithResult(_queuedKey, changeset, 11UL, SinkWriteMode.OnlyWhenAdvancingWatermark);
    }
}
