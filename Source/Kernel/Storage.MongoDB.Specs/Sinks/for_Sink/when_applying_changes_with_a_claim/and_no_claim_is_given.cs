// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_no_claim_is_given(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    readonly ConcurrentQueue<string> _commands = new();

    protected override MongoSinkHarness CreateHarness()
    {
        var harness = base.CreateHarness();
        harness.CommandStarted = command => _commands.Enqueue(command.CommandName);
        return harness;
    }

    async Task Because()
    {
        await _sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(1), 1, SinkWriteMode.Always);
        _commands.Clear();
        await _sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(2), 2, SinkWriteMode.Always);
    }

    [Fact] void should_send_only_the_update() => _commands.ToArray().ShouldEqual(["update"]);
}
