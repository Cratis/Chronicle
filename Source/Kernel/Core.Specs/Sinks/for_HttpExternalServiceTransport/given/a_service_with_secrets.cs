// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Secrets;
using Cratis.Chronicle.Secrets.given;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.given;

/// <summary>
/// An HTTP service whose operations take header and body values from stored secrets, that records what it is called with.
/// </summary>
public class a_service_with_secrets : Specification
{
    protected const string HeaderSecretValue = "the-header-secret-value";
    protected const string BodySecretValue = "the-body-secret-value";
    protected const string InstanceSecretValue = "the-secret-of-this-customer";

    protected HttpRequestMessage _request;
    protected string _body;
    protected InMemorySecretStore _secrets;
    protected HttpExternalServiceTransport _transport;
    protected ExternalServiceCall _call = new("crm", "idem-1", "corr-1", "tenant-a");

    void Establish()
    {
        _secrets = new();
        var factory = Substitute.For<IExternalServiceHttpClientFactory>();
        factory.Create(Arg.Any<ExternalServiceDefinition>()).Returns(_ => Task.FromResult(new HttpClient(new recording_handler(this)) { BaseAddress = new Uri("https://customers.example/api/") }));
        var service = new ExternalServiceDefinition(
            "customers",
            "CustomersApi",
            new(
                ExternalServiceEndpointType.Http,
                new("https://customers.example/api", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
                Writes: new(true, new Dictionary<string, ExternalServiceOperation>
                {
                    ["Put"] = new(
                        ExternalServiceOperationRole.Upsert,
                        "PUT",
                        "/customers/{key}",
                        BodyValues: new Dictionary<string, string> { ["source"] = "chronicle" },
                        HeaderSecrets: new Dictionary<string, string> { ["X-Api-Key"] = "orders-api-key", ["X-Customer-Token"] = "customer-{key}-token" },
                        BodySecrets: new Dictionary<string, string> { ["client_secret"] = "orders-client-secret" }),
                    ["Delete"] = new(
                        ExternalServiceOperationRole.Remove,
                        "DELETE",
                        "/customers/{key}",
                        HeaderSecrets: new Dictionary<string, string> { ["X-Api-Key"] = "orders-api-key" })
                })));
        _transport = new(service, factory, new SecretResolver(_secrets));
    }

    protected void StoreTheSecrets() => Task.WaitAll(
        _secrets.Set(SecretAddress.ForEventStore("crm", "orders-api-key"), HeaderSecretValue),
        _secrets.Set(SecretAddress.ForEventStore("crm", "orders-client-secret"), BodySecretValue),
        _secrets.Set(SecretAddress.ForEventStore("crm", "customer-c-1-token"), InstanceSecretValue));

    sealed class recording_handler(a_service_with_secrets owner) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            owner._request = request;
            owner._body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(string.Empty) };
        }
    }
}
