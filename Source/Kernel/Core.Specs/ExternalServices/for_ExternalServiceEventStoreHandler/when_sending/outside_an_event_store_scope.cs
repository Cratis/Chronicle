// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Observation.Webhooks.Validation;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceEventStoreHandler.when_sending;

public class outside_an_event_store_scope : Specification
{
    bool _carried;

    async Task Because()
    {
        var handler = new ExternalServiceEventStoreHandler { InnerHandler = new capture_handler(request => _carried = request.Options.TryGetValue(WebhookRequestOptions.EventStore, out _)) };
        using var invoker = new HttpMessageInvoker(handler);
        await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://spectrum.example/"), CancellationToken.None);
    }

    [Fact] void should_not_put_an_event_store_on_the_request() => _carried.ShouldBeFalse();

    class capture_handler(Action<HttpRequestMessage> capture) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            capture(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
