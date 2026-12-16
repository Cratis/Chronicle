// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookReactor;

public class when_replaying_basic_then_cleared : given.a_webhook_reactor
{
    readonly List<WebhookAuthorization> _applied = [];
    EventContext _context;

    void Establish()
    {
        _context = EventContext.EmptyWithEventSourceId("webhook") with { EventStore = "store" };
        _webhooksManager.SetAuthorization(Arg.Any<WebhookId>(), Arg.Do<WebhookAuthorization>(_applied.Add)).Returns(Task.CompletedTask);
    }

    async Task Because()
    {
        await _reactor.BasicAuthorizationSet(new("user", "value"), _context);
        await _reactor.AuthorizationCleared(new(), _context);
    }

    [Fact] void should_apply_basic_then_none() => _applied.Count.ShouldEqual(2);
    [Fact] void should_end_with_no_authorization() => _applied[^1].IsT3.ShouldBeTrue();
}
