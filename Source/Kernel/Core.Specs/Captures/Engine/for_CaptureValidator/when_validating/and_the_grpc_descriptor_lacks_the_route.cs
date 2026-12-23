// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Captures.Engine.for_CaptureValidator.when_validating;

public class and_the_grpc_descriptor_lacks_the_route : given.a_capture_validator
{
    IEnumerable<CaptureValidationMessage> _result;

    void Establish()
    {
        _externalServices.GetAll().Returns(
        [
            new ExternalServiceDefinition(
                "spectrum",
                "Spectrum",
                new ExternalServiceEndpoint(
                    ExternalServiceEndpointType.Grpc,
                    new HttpEndpointConfiguration("http://spectrum:50051", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
                    Schema: new GrpcSchema(GrpcSchemaSource.Descriptor, GrpcDescriptorSets.ServiceWithoutMethods())))
        ]);
    }

    async Task Because() => _result = await _validator.Validate(
        _eventStore,
        CreateDefinition(source: new SourceDefinition(SourceType.Api, Api: "Spectrum", Poll: "5m", Route: "spectrum.Resolver/FindVessels")));

    [Fact] void should_have_one_message() => _result.Count().ShouldEqual(1);
    [Fact] void should_name_the_route() => _result.Single().Message.ShouldContain("spectrum.Resolver/FindVessels");
}
