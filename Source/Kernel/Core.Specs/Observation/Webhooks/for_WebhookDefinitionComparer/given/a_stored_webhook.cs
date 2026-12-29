// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookDefinitionComparer.given;

/// <summary>
/// A comparer using the real object comparison, for a webhook that is already stored.
/// </summary>
public class a_stored_webhook : Specification
{
    protected WebhookDefinitionComparer _comparer;

    void Establish()
    {
        var storage = Substitute.For<IStorage>();
        storage.GetEventStore(Arg.Any<EventStoreName>()).Webhooks.Has("webhook").Returns(true);
        _comparer = new(storage, new ObjectComparer(), NullLogger<WebhookDefinitionComparer>.Instance);
    }

    protected Task<WebhookDefinitionComparisonResult> Compare(WebhookAuthorization stored, WebhookAuthorization registered) =>
        _comparer.Compare(new("webhook", "store"), WebhookWith(stored), WebhookWith(registered));

    static WebhookDefinition WebhookWith(WebhookAuthorization authorization) =>
        new("webhook", WebhookOwner.Client, "log", [], new("https://example.com/webhook", authorization, new Dictionary<string, string>()));
}
