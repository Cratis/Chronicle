// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.ExternalServices;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.given;

/// <summary>
/// An HTTP service with a customers resource, that records what it is called with.
/// </summary>
public class a_customers_service : Specification
{
    protected HttpRequestMessage _request;
    protected string _body;
    protected HttpStatusCode _status = HttpStatusCode.OK;
    protected string _response = string.Empty;
    protected HttpExternalServiceTransport _transport;
    protected ExternalServiceCall _call = new("crm", "idem-1", "corr-1");

    protected virtual string Route => "/customers/{key}";

    void Establish()
    {
        var factory = Substitute.For<IExternalServiceHttpClientFactory>();
        factory.Create(Arg.Any<ExternalServiceDefinition>()).Returns(_ => Task.FromResult(new HttpClient(new customers_handler(this)) { BaseAddress = new Uri("https://customers.example/api/") }));
        var service = new ExternalServiceDefinition(
            "customers",
            "CustomersApi",
            new(
                ExternalServiceEndpointType.Http,
                new("https://customers.example/api", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
                Writes: new(
                    true,
                    new Dictionary<string, ExternalServiceOperation>
                    {
                        ["PutCustomer"] = new(ExternalServiceOperationRole.Upsert, "put", Route, new Dictionary<string, string> { ["X-Tenant"] = "acme" }),
                        ["PostCustomer"] = new(ExternalServiceOperationRole.Upsert, "POST", "customers", Body: ExternalServiceOperationBody.None),
                        ["GetCustomer"] = new(ExternalServiceOperationRole.Read, "GET", Route),
                        ["DeleteCustomer"] = new(ExternalServiceOperationRole.Remove, "DELETE", Route)
                    })));
        _transport = new(service, factory);
    }

    sealed class customers_handler(a_customers_service owner) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            owner._request = request;
            owner._body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(owner._status) { Content = new StringContent(owner._response) };
        }
    }
}
