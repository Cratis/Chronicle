// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Webhooks;

/// <summary>
/// Defines a system for working with webhook registrations for the Kernel.
/// </summary>
public interface IWebhooks
{
    /// <summary>
    /// Registers a webhook.
    /// </summary>
    /// <param name="webhookId">The <see cref="WebhookId"/> of the webhook to register.</param>
    /// <param name="targetUrl">The <see cref="WebhookTargetUrl"/>.</param>
    /// <param name="configure">The <see cref="Action{T}"/> for configuring the <see cref="WebhookDefinition"/>.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>A refusal from the kernel is only logged.</remarks>
    Task Register(WebhookId webhookId, WebhookTargetUrl targetUrl, Action<IWebhookDefinitionBuilder> configure);

    /// <summary>
    /// Get all registered webhook definitions for this event store.
    /// </summary>
    /// <returns>A collection of <see cref="WebhookDefinition"/>.</returns>
    /// <exception cref="Contracts.Queries.QueryFailed">The kernel fails or refuses the query.</exception>
    Task<IEnumerable<WebhookDefinition>> GetAll();

    /// <summary>
    /// Get the public keys receivers use to verify the signatures of webhook deliveries from this event store.
    /// </summary>
    /// <remarks>
    /// Includes the active key and any rotated-out key that is still within its overlap window. Retired keys and keys
    /// with an algorithm other than Ed25519 are not returned.
    /// </remarks>
    /// <returns>A collection of <see cref="WebhookSigningPublicKey"/>.</returns>
    /// <exception cref="WebhookSigningKeysQueryFailed">Thrown when the Kernel fails or refuses the query.</exception>
    Task<IEnumerable<WebhookSigningPublicKey>> GetSigningKeys();
}
