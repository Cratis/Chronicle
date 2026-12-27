// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation.Webhooks;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Security;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Webhooks;

/// <summary>
/// Represents an implementation of <see cref="IWebhooks"/>.
/// </summary>
/// <param name="eventTypes">The <see cref="IEventTypes"/>.</param>
/// <param name="eventStore">The <see cref="IEventStore"/>.</param>
/// <param name="logger">The <see cref="ILogger"/>.</param>
public class Webhooks(IEventTypes eventTypes, IEventStore eventStore, ILogger<Webhooks> logger) : IWebhooks
{
    readonly IChronicleServicesAccessor _servicesAccessor = (eventStore.Connection as IChronicleServicesAccessor)!;

    /// <inheritdoc/>
    public async Task Register(WebhookId webhookId, WebhookTargetUrl targetUrl, Action<IWebhookDefinitionBuilder> configure)
    {
        var definitionBuilder = new WebhookDefinitionBuilder(eventTypes);
        configure(definitionBuilder);
        var definition = definitionBuilder.Build(webhookId, targetUrl);
        logger.RegisterWebhook(
            definition.Identifier,
            definition.EventSequenceId);

        var request = new AddWebhooksRequest
        {
            EventStore = eventStore.Name,
            Webhooks = [definition.ToContract()]
        };

        var result = await _servicesAccessor.Services.Webhooks.AddWebhooks(request);
        if (!result.IsSuccess)
        {
            logger.RegisterWebhookFailed(webhookId, string.Join("; ", result.ExceptionMessages.Concat(result.ValidationResults.Select(validation => validation.Message))));
        }
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<WebhookDefinition>> GetAll()
    {
        var request = new GetWebhooksRequest { EventStore = eventStore.Name };
        var result = await _servicesAccessor.Services.Webhooks.GetWebhooks(request);

        return result.EnsureSuccess().Select(w => new WebhookDefinition(
            new WebhookId(w.Identifier),
            w.EventTypes.Select(et => new EventType(new EventTypeId(et.Id), new EventTypeGeneration(et.Generation))),
            new WebhookTarget(
                new WebhookTargetUrl(w.Url),
                OneOf.OneOf<BasicAuthorization, BearerTokenAuthorization, OAuthAuthorization, OneOf.Types.None>.FromT3(default),
                w.Headers.ToDictionary(_ => _.Key, _ => string.Empty))
            {
                HeaderValuesSet = w.Headers.ToDictionary(
                    header => header.Key,
                    header => w.HeaderValuesSet.TryGetValue(header.Key, out var isSet) ? isSet : !string.IsNullOrEmpty(header.Value))
            },
            new EventSequences.EventSequenceId(w.EventSequenceId),
            w.IsReplayable,
            w.IsActive)
        {
            GenerationDelivery = (EventGenerationDelivery)w.GenerationDelivery,
            Signing = w.Signing switch
            {
                Contracts.Observation.Webhooks.WebhookSigningMode.Ed25519 => WebhookSigningMode.Ed25519,
                Contracts.Observation.Webhooks.WebhookSigningMode.Disabled or Contracts.Observation.Webhooks.WebhookSigningMode.Unspecified => WebhookSigningMode.None,
                _ => WebhookSigningMode.None
            }
        });
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<WebhookSigningPublicKey>> GetSigningKeys()
    {
        var request = new GetWebhookSigningKeysRequest { EventStore = eventStore.Name };
        var result = await _servicesAccessor.Services.Webhooks.GetWebhookSigningKeys(request);
        if (!result.IsSuccess)
        {
            throw new WebhookSigningKeysQueryFailed(string.Join("; ", result.ExceptionMessages.Concat(result.ValidationResults.Select(validation => validation.Message))));
        }

        return result.Data
            .Where(key => key.Algorithm == WebhookSigningAlgorithm.Ed25519
                && key.Status != Contracts.Observation.Webhooks.WebhookSigningKeyStatus.Retired)
            .Select(ToPublicKey)
            .ToArray();
    }

    static WebhookSigningPublicKey ToPublicKey(WebhookSigningPublicKeyResponse key) =>
        new(
            key.KeyId,
            key.Status == Contracts.Observation.Webhooks.WebhookSigningKeyStatus.Active ? WebhookSigningKeyStatus.Active : WebhookSigningKeyStatus.Overlap,
            key.PublicKey,
            key.CreatedAt,
            key.OverlapEndsAt);
}
