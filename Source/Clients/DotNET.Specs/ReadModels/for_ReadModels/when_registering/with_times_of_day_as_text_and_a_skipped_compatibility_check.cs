// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_registering;

public class with_times_of_day_as_text_and_a_skipped_compatibility_check : given.a_read_model_with_times_of_day_as_text
{
    Exception _failure;

    void Establish()
    {
        var connection = (IChronicleConnection)Substitute.For(
            [typeof(IChronicleConnection), typeof(IChronicleServicesAccessor), typeof(IKernelCapabilities), typeof(IKernelCompatibilityCheck)], []);
        ((IChronicleServicesAccessor)connection).Services.Returns(_services);
        ((IKernelCapabilities)connection).CapabilitiesAreKnown.Returns(false);
        ((IKernelCapabilities)connection).Capabilities.Returns([]);
        ((IKernelCompatibilityCheck)connection).IsSkipped.Returns(true);
        _eventStore.Connection.Returns(connection);
    }

    async Task Because() => _failure = await Catch.Exception(_readModels.Register);

    [Fact] void should_refuse_the_registration() => _failure.ShouldBeOfExactType<TimesOfDayAsTextNotSupported>();
    [Fact] void should_not_register_anything() => _service.DidNotReceive().RegisterMany(Arg.Any<RegisterManyRequest>());
}
