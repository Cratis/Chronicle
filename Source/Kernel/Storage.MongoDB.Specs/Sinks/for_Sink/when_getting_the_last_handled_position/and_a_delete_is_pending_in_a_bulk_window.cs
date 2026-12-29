// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_getting_the_last_handled_position;

[Collection(MongoDBCollection.Name)]
public class and_a_delete_is_pending_in_a_bulk_window(MongoDBFixture fixture) : Cratis.Chronicle.Storage.Sinks.for_ISink.given.an_accumulating_read_model<MongoSinkHarness>
{
    MongoSinkHarness _mongo;
    ExpandoObject? _stored;
    LastHandledPosition _result;

    protected override MongoSinkHarness CreateHarness() => _mongo = new() { Fixture = fixture };

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 42UL);
        await _sink.BeginBulk();
        var removal = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        removal.InitialState.Returns(new ExpandoObject());
        removal.Changes.Returns([]);
        removal.HasBeenRemoved().Returns(true);
        await _sink.ApplyChanges(_key, removal, 43UL);
    }

    async Task Because()
    {
        _result = await _sink.GetLastHandledPosition(_key);
        _stored = await _sink.FindInPrimaryOrDefault(_key);
    }

    [Fact] public void should_report_no_row() => _result.ShouldEqual(LastHandledPosition.NoRow);
    [Fact] public void should_have_stored_the_pending_delete() => _stored.ShouldBeNull();
}
