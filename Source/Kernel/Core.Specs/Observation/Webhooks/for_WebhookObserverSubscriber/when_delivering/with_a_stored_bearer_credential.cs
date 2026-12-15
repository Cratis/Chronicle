// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookObserverSubscriber.when_delivering;

public class with_a_stored_bearer_credential : given.a_subscriber_with_a_stored_credential
{
    protected override WebhookAuthorization Stored => new BearerTokenAuthorization("cipher");

    async Task Because() => await _subscriber.OnNext("partition", [], new(null));

    [Fact] void should_send_the_plain_token() => _delivered.Authorization.AsT1.Token.Value.ShouldEqual("plain(cipher)");
    [Fact] void should_deliver_to_the_committed_receiver() => _delivered.Url.Value.ShouldEqual("https://receiver.example");
}
