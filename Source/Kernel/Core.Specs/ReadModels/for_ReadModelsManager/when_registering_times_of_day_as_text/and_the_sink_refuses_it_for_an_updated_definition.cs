// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Grpc.Core;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering_times_of_day_as_text;

public class and_the_sink_refuses_it_for_an_updated_definition : given.read_models_with_times_of_day
{
    static readonly ReadModelDefinition _registered = ReadModelIn(WellKnownSinkTypes.SQL, timesOfDay: TimeOfDayFormat.Date);
    RpcException _error;

    async Task Establish()
    {
        RefuseAllIn(WellKnownSinkTypes.SQL);
        await _manager.Register([_registered]);
    }

    async Task Because() => _error = await Catch.Exception<RpcException>(() => _manager.UpdateDefinition(_registered with { TimesOfDay = TimeOfDayFormat.Text }));

    [Fact] void should_fail_with_a_status_that_carries_the_reason() => _error.StatusCode.ShouldEqual(StatusCode.FailedPrecondition);
    [Fact] async Task should_keep_the_registered_format() => (await _manager.GetDefinitions()).Single().TimesOfDay.ShouldEqual(TimeOfDayFormat.Date);
}
