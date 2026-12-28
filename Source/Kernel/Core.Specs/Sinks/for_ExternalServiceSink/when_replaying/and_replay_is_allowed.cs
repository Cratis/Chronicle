// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_replaying;

public class and_replay_is_allowed : given.a_sink
{
    object _during;
    object _after;

    void Establish() => _transport.Stored["customer-1"] = new JsonObject { ["Name"] = "Ada", ["Age"] = 36 };

    async Task Because()
    {
        var context = new ReplayContext(new ReadModelType("customers", ReadModelGeneration.First), "customers", "customers-revert-1", DateTimeOffset.UtcNow);
        await _sink.BeginReplay(context);
        _during = await _sink.FindOrDefault("customer-1");
        await _sink.EndReplay(context);
        _after = await _sink.FindOrDefault("customer-1");
    }

    [Fact] void should_fold_from_empty_state_while_replaying() => _during.ShouldBeNull();
    [Fact] void should_read_the_state_back_afterwards() => _after.ShouldNotBeNull();
}
