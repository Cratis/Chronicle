// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Grpc.Core;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering_times_of_day_as_text;

public class and_sinks_refuse_it : given.read_models_with_times_of_day
{
    RpcException _error;

    void Establish() => RefuseAllIn(WellKnownSinkTypes.SQL);

    async Task Because()
    {
        using var marker = RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.ReadModels);
        _error = (RpcException)await Catch.Exception(() => _manager.Register(
        [
            ReadModelIn(WellKnownSinkTypes.MongoDB, "supported"),
            ReadModelIn(WellKnownSinkTypes.SQL, "first"),
            ReadModelIn(WellKnownSinkTypes.SQL, "second")
        ]));
    }

    [Fact] void should_fail_with_a_status_that_carries_the_reason() => _error.StatusCode.ShouldEqual(StatusCode.FailedPrecondition);
    [Fact] void should_name_the_first_read_model() => _error.Status.Detail.ShouldContain("'first'");
    [Fact] void should_name_the_second_read_model() => _error.Status.Detail.ShouldContain("'second'");
    [Fact] void should_not_name_the_supported_read_model() => _error.Status.Detail.Contains("'supported'").ShouldBeFalse();
    [Fact] async Task should_not_store_any_definition() => (await _manager.GetDefinitions()).ShouldBeEmpty();
    [Fact] async Task should_not_set_any_definition() => await _readModelGrain.DidNotReceive().SetDefinition(Arg.Any<ReadModelDefinition>());
    [Fact] void should_not_request_or_start_replays() => _sinkChangeReplays.ReceivedCalls().ShouldBeEmpty();
    [Fact] void should_count_a_refusal() => _telemetry.Received(1).Outcome(RegistrationKind.ReadModels, KernelRegistrationOutcome.Refused);
    [Fact] void should_not_count_a_failure() => _telemetry.DidNotReceive().Outcome(RegistrationKind.ReadModels, KernelRegistrationOutcome.Failed);
}
