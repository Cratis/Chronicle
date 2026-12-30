// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.ExternalServices;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_building_requests_with_secrets;

public class a_kernel_without_a_secret_store : Specification
{
    Exception _error;

    async Task Because()
    {
        var factory = Substitute.For<IExternalServiceHttpClientFactory>();
        factory.Create(Arg.Any<ExternalServiceDefinition>()).Returns(_ => Task.FromResult(new HttpClient { BaseAddress = new Uri("https://customers.example/api/") }));
        var service = new ExternalServiceDefinition(
            "customers",
            "CustomersApi",
            new(
                ExternalServiceEndpointType.Http,
                new("https://customers.example/api", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
                Writes: new(true, new Dictionary<string, ExternalServiceOperation>
                {
                    ["Put"] = new(ExternalServiceOperationRole.Upsert, "PUT", "/customers/{key}", HeaderSecrets: new Dictionary<string, string> { ["X-Api-Key"] = "orders-api-key" })
                })));
        _error = await Catch.Exception(() => new HttpExternalServiceTransport(service, factory).Upsert("Put", "c-1", new JsonObject(), new("crm", string.Empty, string.Empty), CancellationToken.None));
    }

    [Fact] void should_fail_the_call_naming_the_secret() => _error.Message.ShouldContain("'orders-api-key'");
}
