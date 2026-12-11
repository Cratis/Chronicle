// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Webhooks.Validation;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Represents a <see cref="DelegatingHandler"/> that puts the event store of <see cref="ExternalServiceEventStoreScope"/> on a request
/// that does not carry one, so the validation and connection handlers after it apply that event store's target policy.
/// </summary>
public class ExternalServiceEventStoreHandler : DelegatingHandler
{
    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!request.Options.TryGetValue(WebhookRequestOptions.EventStore, out _) && ExternalServiceEventStoreScope.Current is { } eventStore)
        {
            request.Options.Set(WebhookRequestOptions.EventStore, eventStore);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
