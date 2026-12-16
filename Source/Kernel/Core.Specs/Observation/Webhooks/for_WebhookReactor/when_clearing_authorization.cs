// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookReactor;

public class when_clearing_authorization : given.a_webhook_reactor
{
    async Task Because() => await _reactor.AuthorizationCleared(new(), EventContext.EmptyWithEventSourceId("webhook") with { EventStore = "store" });

    [Fact] void should_set_no_authorization() => _webhooksManager.Received(1).SetAuthorization("webhook", Arg.Is<WebhookAuthorization>(_ => _.IsT3));
}
