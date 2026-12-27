// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_registering.given;

public class a_read_model_with_times_of_day_as_text : all_dependencies_with_configured_sink
{
    protected Contracts.ReadModels.IReadModels _service;
    protected RegisterManyRequest _request;

    protected virtual Type ReadModelType => typeof(Shift);

    void Establish()
    {
        var handler = Substitute.For<IProjectionHandler>();
        handler.ReadModelType.Returns(ReadModelType);
        handler.Id.Returns(new ProjectionId("shifts"));
        _projections.GetAllHandlers().Returns([handler]);
        _projections.HasFor<Shift>().Returns(true);
        _reducers.GetAllHandlers().Returns([]);
        _service = Substitute.For<Contracts.ReadModels.IReadModels>();
        _services.ReadModels.Returns(_service);
        _service.When(service => service.RegisterMany(Arg.Any<RegisterManyRequest>())).Do(call => _request = call.Arg<RegisterManyRequest>());
    }

    protected void ConnectToKernelWith(params string[] capabilities)
    {
        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor, IKernelCapabilities>();
        ((IChronicleServicesAccessor)connection).Services.Returns(_services);
        ((IKernelCapabilities)connection).CapabilitiesAreKnown.Returns(true);
        ((IKernelCapabilities)connection).Capabilities.Returns(capabilities);
        _eventStore.Connection.Returns(connection);
    }

    [TimesOfDayAsText]
    protected record Shift(Guid Id, TimeOnly Start);

    [TimesOfDayAsText, Passive]
    protected record PassiveShift(Guid Id, TimeOnly Start);
}
