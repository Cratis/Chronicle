// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Orleans.CodeGeneration;
using Orleans.Concurrency;

namespace Cratis.Chronicle.Observation.Webhooks;

/// <summary>
/// Defines a system that is responsible for supervises webhooks in the system.
/// </summary>
[Version(2)]
public interface IWebhooks : IGrainWithStringKey
{
    /// <summary>
    /// Ensure the existence of the webhook manager.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Interleaved because it does nothing - its whole purpose is to force activation, so there is no
    /// state for non-reentrancy to protect and nothing to gain from queueing it behind real work.
    /// </remarks>
    [AlwaysInterleave]
    Task Ensure();

    /// <summary>
    /// Checks whether a webhook has any observers with a retained Gone fault.
    /// </summary>
    /// <param name="webhookId">The registered webhook.</param>
    /// <returns>Whether explicit re-registration needs to reactivate a retired observer.</returns>
    Task<bool> HasGoneRetiredObservers(WebhookId webhookId);

    /// <summary>
    /// Reactivates Gone-retired observers of an explicitly re-registered webhook.
    /// </summary>
    /// <param name="webhookId">The registered webhook.</param>
    /// <returns>Awaitable task.</returns>
    Task ReactivateAfterRegistration(WebhookId webhookId);

    /// <summary>
    /// Retries the deferred reactivation of one namespace's Gone-retired observer.
    /// </summary>
    /// <param name="webhookId">The registered webhook.</param>
    /// <param name="namespaceName">The namespace of the observer asking for the retry.</param>
    /// <param name="lifecycleId">The alert lifecycle of the retirement; a request for another lifecycle does nothing.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The observer asks from its own turn and the manager calls back into that observer, so awaiting the manager would
    /// deadlock; the call is therefore one-way. It can be lost without an error, so the observer keeps asking until its
    /// lifecycle is over.
    /// </remarks>
    [OneWay]
    Task RetryReactivation(WebhookId webhookId, EventStoreNamespaceName namespaceName, Guid lifecycleId);

    /// <summary>
    /// Get all the <see cref="WebhookDefinition">webhook definitions</see> available.
    /// </summary>
    /// <returns>A collection of <see cref="WebhookDefinition"/>.</returns>
    Task<IEnumerable<WebhookDefinition>> GetWebhookDefinitions();

    /// <summary>
    /// Add a <see cref="WebhookDefinition"/> for the event store it belongs to.
    /// </summary>
    /// <param name="definition">The <see cref="WebhookDefinition"/> to add.</param>
    /// <returns>Awaitable task.</returns>
    Task Add(WebhookDefinition definition);

    /// <summary>
    /// Update a <see cref="WebhookDefinition"/> for the event store it belongs to.
    /// </summary>
    /// <param name="definition">The <see cref="WebhookDefinition"/> to update.</param>
    /// <returns>Awaitable task.</returns>
    Task Update(WebhookDefinition definition);

    /// <summary>
    /// Set the authorization for a webhook.
    /// </summary>
    /// <param name="webhookId">The <see cref="WebhookId"/>.</param>
    /// <param name="authorization">The <see cref="WebhookAuthorization"/>.</param>
    /// <returns>Awaitable task.</returns>
    Task SetAuthorization(WebhookId webhookId, WebhookAuthorization authorization);

    /// <summary>
    /// Set the event types for a webhook.
    /// </summary>
    /// <param name="webhookId">The <see cref="WebhookId"/>.</param>
    /// <param name="eventTypes">The event types.</param>
    /// <returns>Awaitable task.</returns>
    Task SetEventTypes(WebhookId webhookId, IEnumerable<EventType> eventTypes);

    /// <summary>
    /// Set the target URL for a webhook.
    /// </summary>
    /// <param name="webhookId">The <see cref="WebhookId"/>.</param>
    /// <param name="targetUrl">The <see cref="WebhookTargetUrl"/>.</param>
    /// <returns>Awaitable task.</returns>
    Task SetTargetUrl(WebhookId webhookId, WebhookTargetUrl targetUrl);

    /// <summary>
    /// Set the target headers for a webhook.
    /// </summary>
    /// <param name="webhookId">The <see cref="WebhookId"/>.</param>
    /// <param name="headers">The target headers.</param>
    /// <returns>Awaitable task.</returns>
    Task SetTargetHeaders(WebhookId webhookId, IReadOnlyDictionary<string, string> headers);

    /// <summary>
    /// Remove a <see cref="WebhookId"/> for the event store it belongs to.
    /// </summary>
    /// <param name="webhookId">The <see cref="WebhookId"/> to remove.</param>
    /// <returns>Awaitable task.</returns>
    Task Remove(WebhookId webhookId);
}
