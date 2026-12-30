// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Observation.Webhooks.Validation;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceHttpClientFactory.given;

public class a_managed_identity_service : Specification
{
    protected IManagedIdentityTokens _tokens;
    protected IExternalServiceTargetPolicy _policy;
    protected ExternalServiceDefinition _definition;
    protected List<HttpRequestMessage> _sent;
    protected List<string?> _authorizations;
    protected HttpStatusCode _status = HttpStatusCode.OK;
    protected HttpClient _transport;
    protected ExternalServiceHttpClientFactory _factory;

    void Establish()
    {
        _sent = [];
        _authorizations = [];
        _tokens = Substitute.For<IManagedIdentityTokens>();
        _tokens.AcquireToken(Arg.Any<ManagedIdentityAuthorization>(), Arg.Any<CancellationToken>()).Returns(new AccessTokenInfo("workload-token", DateTimeOffset.UtcNow.AddHours(1)));
        _policy = Substitute.For<IExternalServiceTargetPolicy>();
        _policy.CheckManagedIdentity(Arg.Any<ManagedIdentityAuthorization>(), Arg.Any<string>(), Arg.Any<EventStoreName?>()).Returns(WebhookTargetValidation.Allowed);
        _transport = new(new recording_handler(request =>
        {
            _sent.Add(request);
            _authorizations.Add(request.Headers.Authorization?.ToString());
            return new HttpResponseMessage(_status);
        }));
        var clients = Substitute.For<IHttpClientFactory>();
        clients.CreateClient(Arg.Any<string>()).Returns(_transport);
        _factory = new(clients, Substitute.For<IOAuthClient>(), _tokens, Substitute.For<IExternalServiceSecrets>().PassingThrough(), _policy);
        _definition = new("orders", "Orders", new(ExternalServiceEndpointType.Http, Http: new("https://orders.example", new ManagedIdentityAuthorization("client", "api://orders/.default"), new Dictionary<string, string>())));
    }

    void Destroy() => _transport.Dispose();

    class recording_handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(respond(request));
    }
}
