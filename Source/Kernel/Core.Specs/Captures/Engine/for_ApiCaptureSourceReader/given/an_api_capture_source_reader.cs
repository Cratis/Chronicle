// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ExternalServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.given;

public class an_api_capture_source_reader : Specification
{
    protected EventStoreName _eventStore = "orders";
    protected ApiCaptureSourceReader _reader;
    protected HttpRequestMessage _request;
    protected IWebhookTargetPolicy _policy;
    protected SourceDefinition _source;
    protected HttpContent? _content;
    protected Func<HttpRequestMessage, HttpResponseMessage>? _respond;
    protected int _maximumPages = new CapturesOptions().MaximumPages;
    protected int _maximumResponseBytes = new CapturesOptions().MaximumResponseBytes;
    HttpClient _client;

    void Establish()
    {
        var storage = Substitute.For<IStorage>();
        var store = Substitute.For<IEventStoreStorage>();
        var services = Substitute.For<IExternalServiceDefinitionsStorage>();
        storage.GetEventStore(_eventStore).Returns(store);
        store.ExternalServices.Returns(services);
        services.GetAll().Returns([new ExternalServiceDefinition("orders", "OrdersApi", new(ExternalServiceEndpointType.Http))]);
        _policy = Substitute.For<IWebhookTargetPolicy>();
        _policy.CheckAuthority(Arg.Any<Uri>(), Arg.Any<EventStoreName?>()).Returns(WebhookTargetValidation.Allowed);
        var handler = new WebhookValidationHandler(_policy, Substitute.For<ILogger<WebhookValidationHandler>>())
        {
            InnerHandler = new capture_handler(request => _request = request, () => _content ?? new StringContent("[]"), request => _respond?.Invoke(request))
        };
        _client = new(handler) { BaseAddress = new Uri("https://orders.example/") };
        var factory = Substitute.For<IExternalServiceHttpClientFactory>();
        factory.Create(Arg.Any<ExternalServiceDefinition>()).Returns(_client);
        var options = Substitute.For<IOptions<ChronicleOptions>>();
        options.Value.Returns(_ => new ChronicleOptions { Captures = new() { MaximumResponseBytes = _maximumResponseBytes, MaximumPages = _maximumPages } });
        _reader = new(storage, factory, Substitute.For<IGrpcCaptureSourceReader>(), options);
        _source = new(SourceType.Api, Api: "OrdersApi", Route: "orders");
    }

    void Destroy() => _client.Dispose();

    class capture_handler(Action<HttpRequestMessage> capture, Func<HttpContent> content, Func<HttpRequestMessage, HttpResponseMessage?> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            capture(request);
            return Task.FromResult(respond(request) ?? new HttpResponseMessage(HttpStatusCode.OK) { Content = content() });
        }
    }
}
