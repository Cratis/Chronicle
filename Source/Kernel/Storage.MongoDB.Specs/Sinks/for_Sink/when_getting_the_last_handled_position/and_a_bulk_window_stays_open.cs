// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_getting_the_last_handled_position;

[Collection(MongoDBCollection.Name)]
public class and_a_bulk_window_stays_open(MongoDBFixture fixture) : Cratis.Chronicle.Storage.Sinks.for_ISink.given.an_accumulating_read_model<MongoSinkHarness>
{
    MongoSinkHarness _mongo;
    BulkFlushResult _before;
    BulkFlushResult _after;
    LastHandledPosition _result;

    protected override MongoSinkHarness CreateHarness() => _mongo = new() { Fixture = fixture };

    async Task Establish()
    {
        await _sink.BeginBulk();
        _before = await _sink.FlushBulk();
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 42UL);
    }

    async Task Because()
    {
        _result = await _sink.GetLastHandledPosition(_key);
        _after = await _sink.FlushBulk();
    }

    [Fact] public void should_report_the_position() => _result.ShouldEqual(LastHandledPosition.At(42UL));
    [Fact] public void should_keep_the_window() => _after.WindowId.ShouldEqual(_before.WindowId);
}
