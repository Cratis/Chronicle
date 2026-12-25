// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

[Collection(MongoDBCollection.Name)]
public class and_a_window_opens_during_the_write(MongoDBFixture fixture) : given.a_bulk_sink(fixture)
{
    IChangeset<AppendedEvent, ExpandoObject> _changeset;
    Task _opened;
    bool _storedOnReturn;

    async Task Establish()
    {
        await _sink.EndBulk();

        var changes = Changes(2);
        _changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        _changeset.InitialState.Returns(changes.InitialState);
        _changeset.CurrentState.Returns(changes.CurrentState);

        // Reading the changes is part of planning the write, so the window opens after the sink has seen none.
        _changeset.Changes.Returns(_ =>
        {
            _opened ??= _sink.BeginBulk();
            return changes.Changes;
        });
    }

    async Task Because()
    {
        await _sink.ApplyChangesImmediatelyWithResult(_futureKey, _changeset, 2UL, SinkWriteMode.Always);
        _storedOnReturn = (await Document(_futureKey))?["count"].AsInt32 == 2;
        await _opened;
    }

    [Fact] void should_store_the_write_before_returning() => _storedOnReturn.ShouldBeTrue();
}
