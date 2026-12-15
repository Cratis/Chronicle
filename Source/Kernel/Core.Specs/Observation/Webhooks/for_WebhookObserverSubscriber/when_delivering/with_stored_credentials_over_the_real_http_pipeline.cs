// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookObserverSubscriber.when_delivering;

public class with_a_stored_basic_credential_over_the_real_http_pipeline : given.a_webhook_delivery
{
    protected override WebhookTarget Target => new("https://receiver.example/hook", new BasicAuthorization("user", "cipher"), new Dictionary<string, string>());

    protected override WebhookDefinition StaleSnapshot(WebhookDefinition committed) => committed with { Target = new("https://stale.example/old", new BasicAuthorization("stale", "stale-cipher"), new Dictionary<string, string>()) };

    protected override IWebhookHttpClientFactory CreateHttpClientFactory()
    {
        _encryption.Decrypt("cipher").Returns("plain");
        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_receiver, false));
        return new WebhookHttpClientFactory(httpClientFactory, Substitute.For<IOAuthClient>());
    }

    async Task Because() => _deliveryResult = await _subscriber.OnNext(_partition, _events, _context);

    [Fact] void should_send_one_request() => _receiver.Authorizations.Count.ShouldEqual(1);
    [Fact] void should_send_the_plain_password() => _receiver.Authorizations[0]!.Parameter.ShouldEqual(Convert.ToBase64String("user:plain"u8.ToArray()));
    [Fact] void should_use_the_basic_scheme() => _receiver.Authorizations[0]!.Scheme.ShouldEqual("Basic");
    [Fact] void should_send_to_the_committed_receiver() => _receiver.RequestUris[0]!.ToString().ShouldEqual("https://receiver.example/hook");
}

public class with_a_stored_bearer_credential_over_the_real_http_pipeline : given.a_webhook_delivery
{
    protected override WebhookTarget Target => new("https://receiver.example/hook", new BearerTokenAuthorization("cipher"), new Dictionary<string, string>());

    protected override WebhookDefinition StaleSnapshot(WebhookDefinition committed) => committed with { Target = new("https://stale.example/old", new BasicAuthorization("stale", "stale-cipher"), new Dictionary<string, string>()) };

    protected override IWebhookHttpClientFactory CreateHttpClientFactory()
    {
        _encryption.Decrypt("cipher").Returns("plain");
        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_receiver, false));
        return new WebhookHttpClientFactory(httpClientFactory, Substitute.For<IOAuthClient>());
    }

    async Task Because() => _deliveryResult = await _subscriber.OnNext(_partition, _events, _context);

    [Fact] void should_send_one_request() => _receiver.Authorizations.Count.ShouldEqual(1);
    [Fact] void should_send_the_plain_token() => _receiver.Authorizations[0]!.Parameter.ShouldEqual("plain");
    [Fact] void should_use_the_bearer_scheme() => _receiver.Authorizations[0]!.Scheme.ShouldEqual("Bearer");
    [Fact] void should_send_to_the_committed_receiver() => _receiver.RequestUris[0]!.ToString().ShouldEqual("https://receiver.example/hook");
}
