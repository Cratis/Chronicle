// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation.Webhooks.Signing;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;
using Orleans.Providers;

namespace Cratis.Chronicle.Observation.Webhooks;

/// <summary>
/// Represents an implementation of <see cref="IWebhookObserverSubscriber"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="WebhookObserverSubscriber"/> class.
/// </remarks>
/// <param name="webhookMediator">The <see cref="IWebhookMediator"/>.</param>
/// <param name="encryption">The <see cref="IEncryption"/>.</param>
/// <param name="logger">The logger.</param>
/// <param name="generationRelease">The pinned generation release boundary.</param>
/// <param name="storage">Storage for the authoritative webhook policy and pinned event schemas.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.Webhooks)]
public class WebhookObserverSubscriber(
    IWebhookMediator webhookMediator,
    IEncryption encryption,
    ILogger<WebhookObserverSubscriber> logger,
    IEventGenerationRelease generationRelease,
    IStorage storage) : Grain<WebhookDefinition>, IWebhookObserverSubscriber, INotifyWebhookDefinitionsChanged
{
    ObserverKey _key = ObserverKey.NotSet;

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        (_key, _) = this.GetKeys();
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Drain() => Task.CompletedTask;

    /// <inheritdoc/>
    public Task<ObserverSubscriberResult> OnNext(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context) =>
        OnNext(partition, events, context, CancellationToken.None);

    /// <inheritdoc/>
    public async Task<ObserverSubscriberResult> OnNext(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context, CancellationToken cancellationToken)
    {
        AppendedEvent[] batch;
        WebhookMessageIdentity? signingIdentity;
        WebhookTarget target;
        Storage.Observation.ObserverState source;
        try
        {
            // Live work, partition jobs and probes dispatch here. Queued jobs may outlive the observer activation.
            source = await storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace).Observers.Get(_key.ObserverId);
            if (source?.WebhookRetirement is not null)
            {
                return ObserverSubscriberResult.Disconnected();
            }

            // Read the committed policy once, rather than relying on a possibly stale grain snapshot.
            var definition = await storage.GetEventStore(_key.EventStore).Webhooks.Get(_key.ObserverId);
            if (definition.Signing is not (WebhookSigningMode.None or WebhookSigningMode.Ed25519)) throw new WebhookSigningUnavailable();
            batch = (await ReleaseMismatches(events, definition)).ToArray();

            // A signed webhook is never delivered unsigned: with nothing to sign there is nothing to send.
            if (definition.Signing == WebhookSigningMode.Ed25519 && batch.Length == 0)
            {
                return ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable);
            }

            signingIdentity = CreateSigningIdentity(definition.Signing, partition, batch, context);

            // Deliver to the receiver and with the credential of the same committed definition, not the grain snapshot.
            target = DecryptAuthorization(definition.Target);
        }
        catch (Exception error)
        {
            return HandleError(error);
        }

        var onNextResult = await webhookMediator.Deliver(_key.EventStore, target, partition, batch, signingIdentity: signingIdentity, cancellationToken: cancellationToken);
        if (onNextResult.Deferral is { } deferral)
        {
            return new(ObserverSubscriberState.Deferred, onNextResult.LastHandled, [], string.Empty) { Deferral = deferral };
        }

        if (!onNextResult.IsSuccess)
        {
            var diagnostic = WebhookDiagnostics.Describe(target, onNextResult.Error!);
            logger.DeliveryFailed(_key, diagnostic);
            return new(ObserverSubscriberState.Failed, onNextResult.LastHandled, [diagnostic], string.Empty)
            {
                FailurePolicy = onNextResult.FailurePolicy,
                FailedAt = onNextResult.FailurePolicy == WebhookDeliveryFailurePolicy.ParkPartition && batch.Length > 0
                    ? batch[0].Context.SequenceNumber
                    : EventSequenceNumber.Unavailable,
                WebhookGone = onNextResult.FailurePolicy == WebhookDeliveryFailurePolicy.ParkPartition && source is not null
                    ? new(source.AlertLifecycleId, new(WebhookDiagnostics.Authority(target.Url), DateTimeOffset.UtcNow))
                    : null
            };
        }

        logger.SuccessfullyHandledAllEvents(_key);
        return ObserverSubscriberResult.Ok(batch.LastOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable);

        ObserverSubscriberResult HandleError(Exception error)
        {
            var diagnostic = WebhookDiagnostics.Describe(State.Target, error);
            logger.DeliveryFailed(_key, diagnostic);
            return new ObserverSubscriberResult(
                ObserverSubscriberState.Failed,
                EventSequenceNumber.Unavailable,
                [diagnostic],
                string.Empty);
        }
    }

    /// <inheritdoc/>
    public Task OnWebhookDefinitionsChanged() => ReadStateAsync();

    WebhookTarget DecryptAuthorization(WebhookTarget target) => target with
    {
        Authorization = target.Authorization.Match(
            basic => (WebhookAuthorization)(basic with { Password = new(encryption.Decrypt(basic.Password.Value)) }),
            bearer => (WebhookAuthorization)(bearer with { Token = new(encryption.Decrypt(bearer.Token.Value)) }),
            oauth => (WebhookAuthorization)(oauth with { ClientSecret = encryption.Decrypt(oauth.ClientSecret) }),
            none => (WebhookAuthorization)none,
            managedIdentity => (WebhookAuthorization)managedIdentity)
    };

    WebhookMessageIdentity? CreateSigningIdentity(WebhookSigningMode signing, Key partition, AppendedEvent[] batch, ObserverSubscriberContext context) =>
        signing == WebhookSigningMode.Ed25519
            ? WebhookMessageIdentity.ForEvents(_key, partition, batch, context.ReplayEpoch)
            : null;

    async Task<IEnumerable<AppendedEvent>> ReleaseMismatches(IEnumerable<AppendedEvent> events, WebhookDefinition definition)
    {
        if (definition.GenerationDelivery != EventGenerationDelivery.Pinned)
        {
            return events;
        }

        var pins = definition.EventTypes.Distinct().ToDictionary(_ => _.Id);
        var schemas = new Dictionary<EventType, EventTypeSchema>();
        var released = new List<AppendedEvent>();
        foreach (var @event in events)
        {
            if (pins.TryGetValue(@event.Context.EventType.Id, out var pin) && pin != @event.Context.EventType)
            {
                if (!schemas.ContainsKey(pin))
                {
                    schemas[pin] = await storage.GetEventStore(_key.EventStore).EventTypes.GetFor(pin.Id, pin.Generation);
                }

                // Incoming history is plaintext. Release only protected storage, then restore this dispatch's context.
                var stored = await storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace).GetEventSequence(_key.EventSequenceId).GetEventAt(@event.Context.SequenceNumber);
                var selected = (await generationRelease.ReleaseForDelivery(_key.EventStore, [pin], schemas, [stored])).Single();
                released.Add(selected with { Context = @event.Context with { EventType = selected.Context.EventType, Hash = selected.Context.Hash } });
            }
            else
            {
                // Matching generations were already released by the observer; do not release them twice.
                released.Add(@event);
            }
        }

        return released;
    }
}
