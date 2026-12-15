// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookObserverSubscriber.when_delivering;

public class with_a_stored_basic_credential : given.a_subscriber_with_a_stored_credential
{
    protected override WebhookAuthorization Stored => new BasicAuthorization("user", "cipher");

    async Task Because() => await _subscriber.OnNext("partition", [], new(null));

    [Fact] void should_send_the_plain_password() => _delivered.Authorization.AsT0.Password.Value.ShouldEqual("plain(cipher)");
    [Fact] void should_keep_the_username() => _delivered.Authorization.AsT0.Username.Value.ShouldEqual("user");
    [Fact] void should_deliver_to_the_committed_receiver() => _delivered.Url.Value.ShouldEqual("https://receiver.example");
}
