// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_replaying;

public class and_replay_is_derived_and_every_write_is_idempotent : given.a_sink
{
    Exception _result;

    protected override Concepts.Sinks.ExternalServiceReplay Replay => Concepts.Sinks.ExternalServiceReplay.Derived;

    protected override string UpsertVerb => "PUT";

    async Task Because() => _result = await Catch.Exception(() => _sink.BeginReplay(new ReplayContext(new ReadModelType("customers", ReadModelGeneration.First), "customers", "customers-revert-1", DateTimeOffset.UtcNow)));

    [Fact] void should_accept_the_replay() => _result.ShouldBeNull();
}
