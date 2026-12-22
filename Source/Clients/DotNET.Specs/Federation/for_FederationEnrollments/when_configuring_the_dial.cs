// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Federation;

namespace Cratis.Chronicle.Federation.for_FederationEnrollments;

public class when_configuring_the_dial : Specification
{
    FederationEnrollments _enrollments;
    ConfigureFederationDialRequest _request;

    void Establish()
    {
        var wire = Substitute.For<IFederation>();
        wire.ConfigureFederationDial(Arg.Any<ConfigureFederationDialRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>())
            .Returns(call =>
            {
                _request = call.Arg<ConfigureFederationDialRequest>();
                return new CommandResult();
            });
        var services = Substitute.For<IServices>();
        services.Federation.Returns(wire);
        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor>();
        ((IChronicleServicesAccessor)connection).Services.Returns(services);
        _enrollments = new(connection);
    }

    async Task Because() => await _enrollments.ConfigureDial("customer", "Direct", serveEventTypes: ["one"]);

    [Fact] void should_name_the_event_store() => _request.EventStore.ShouldEqual("customer");
    [Fact] void should_name_the_source() => _request.LogicalSource.ShouldEqual("Direct");
    [Fact] void should_use_the_default_namespace() => _request.Namespace.ShouldEqual("Default");
    [Fact] void should_serve_by_default() => _request.Serve.ShouldBeTrue();
    [Fact] void should_pass_what_is_served() => _request.ServeEventTypes.ToArray().ShouldEqual(["one"]);
}
