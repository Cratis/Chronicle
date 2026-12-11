// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Observation.Webhooks.Validation;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceEventStoreHandler.when_sending;

public class within_an_event_store_scope : Specification
{
    EventStoreName? _carried;

    async Task Because()
    {
        var handler = new ExternalServiceEventStoreHandler { InnerHandler = new capture_handler(request => _carried = request.Options.TryGetValue(WebhookRequestOptions.EventStore, out var store) ? store : null) };
        using var invoker = new HttpMessageInvoker(handler);
        using var scope = ExternalServiceEventStoreScope.Enter("orders");
        await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://spectrum.example/"), CancellationToken.None);
    }

    [Fact] void should_put_the_event_store_on_the_request() => _carried.ShouldEqual((EventStoreName)"orders");

    class capture_handler(Action<HttpRequestMessage> capture) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            capture(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
