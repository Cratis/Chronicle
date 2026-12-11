// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Captures.Engine.for_CaptureValidator.when_validating;

public class and_grpc_route_is_not_a_method : given.a_capture_validator
{
    IEnumerable<CaptureValidationMessage> _result;

    void Establish() =>
        _externalServices.GetAll().Returns(
        [
            new ExternalServiceDefinition(
                "spectrum",
                "Spectrum",
                new ExternalServiceEndpoint(
                    ExternalServiceEndpointType.Grpc,
                    new HttpEndpointConfiguration("http://spectrum:50051", ExternalServiceAuthorization.None, new Dictionary<string, string>())))
        ]);

    async Task Because() => _result = await _validator.Validate(
        _eventStore,
        CreateDefinition(source: new SourceDefinition(SourceType.Api, Api: "Spectrum", Poll: "5m", Route: "/parameters")));

    [Fact] void should_have_one_message() => _result.Count().ShouldEqual(1);
    [Fact] void should_ask_for_a_service_and_a_method() => _result.First().Message.ShouldContain("must name a service and a method");
}
