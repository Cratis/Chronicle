// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.when_validating;

public class and_the_source_is_not_set : Specification
{
    [Fact]
    public async Task should_refuse_before_accessing_the_grain_that_appends_contributions()
    {
        var scenario = ChronicleCommandScenario.For<ContributeToEventStoreSubscription>();
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Is<EventStoreName>(name => name.Value == "target")).Returns(true);
        var grainFactory = Substitute.For<IGrainFactory>();
        scenario.Services.AddSingleton(storage);
        scenario.Services.AddSingleton(grainFactory);

        var result = await scenario.Execute(new(EventStoreName.NotSet, "target", "subscription", "owner", [new() { Id = "first", Generation = 1 }], EventGenerationDelivery.Compatibility, []));

        result.ShouldHaveValidationErrors();
        grainFactory.ReceivedCalls().ShouldBeEmpty();
    }
}
