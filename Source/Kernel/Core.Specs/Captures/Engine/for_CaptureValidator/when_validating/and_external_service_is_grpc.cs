// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Captures.Engine.for_CaptureValidator.when_validating;

public class and_external_service_is_grpc : given.a_capture_validator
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
        CreateDefinition(source: new SourceDefinition(SourceType.Api, Api: "Spectrum", Poll: "5m", Route: "spectrum.Parameters/FindParametersStream")));

    [Fact] void should_have_no_messages() => _result.ShouldBeEmpty();
}
