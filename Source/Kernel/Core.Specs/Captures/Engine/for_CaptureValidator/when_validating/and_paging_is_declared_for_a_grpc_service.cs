// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Captures.Engine.for_CaptureValidator.when_validating;

public class and_paging_is_declared_for_a_grpc_service : given.a_capture_validator
{
    IEnumerable<CaptureValidationMessage> _result;

    void Establish() => _externalServices.GetAll().Returns(
    [
        new ExternalServiceDefinition("customers-api", ExternalServiceName, new(ExternalServiceEndpointType.Grpc, new HttpEndpointConfiguration("https://example.com", ExternalServiceAuthorization.None, new Dictionary<string, string>())))
    ]);

    async Task Because() => _result = await _validator.Validate(
        _eventStore,
        CreateDefinition(source: new SourceDefinition(SourceType.Api, Api: ExternalServiceName, Poll: "5m", Route: "pkg.Customers/List", Paging: "link")));

    [Fact] void should_say_paging_is_for_http_services() => _result.ShouldContain(_ => _.Message.Contains("HTTP external services", StringComparison.Ordinal));
}
