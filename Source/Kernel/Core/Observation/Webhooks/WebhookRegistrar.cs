// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WebhookDefinition = Cratis.Chronicle.Contracts.Observation.Webhooks.WebhookDefinition;

namespace Cratis.Chronicle.Observation.Webhooks;

/// <summary>
/// Registers webhooks, and tests the endpoints and authorizations they point at.
/// </summary>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="webhookDefinitionComparer"><see cref="IWebhookDefinitionComparer"/> for comparing webhook definitions.</param>
/// <param name="encryption"><see cref="IEncryption"/> for encrypting sensitive data.</param>
/// <param name="oauthClient"><see cref="IOAuthClient"/> for testing OAuth authorization.</param>
/// <param name="webhookMediator"><see cref="IWebhookMediator"/> for testing webhook endpoints.</param>
/// <param name="options"><see cref="IOptions{ChronicleOptions}"/> for configuration.</param>
/// <param name="storage">Storage for validating registered event generations.</param>
/// <param name="logger">The logger for probe failures, not exposed to callers.</param>
/// <param name="targetPolicy">The operator approval policy. Without it managed identity registrations are refused.</param>
/// <remarks>
/// Registering a webhook is a diff, not a write: the definition is compared with what is stored and only what
/// actually changed becomes an event. Testing lives here too, because a validator has to ask the same questions
/// - can we reach it, can we get a token - before the command is allowed to run at all.
/// </remarks>
public sealed class WebhookRegistrar(
    IGrainFactory grainFactory,
    IWebhookDefinitionComparer webhookDefinitionComparer,
    IEncryption encryption,
    IOAuthClient oauthClient,
    IWebhookMediator webhookMediator,
    IOptions<ChronicleOptions> options,
    IStorage storage,
    ILogger<WebhookRegistrar> logger,
    IWebhookTargetPolicy? targetPolicy = null)
{
    const string WebhookTestPartitionKey = "test";
    readonly TimeSpan _webhookTestTimeout = TimeSpan.FromSeconds(options.Value.Webhooks.TestTimeoutSeconds);

    /// <summary>
    /// Adds or updates a set of webhook definitions for an event store.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the webhooks belong to.</param>
    /// <param name="webhooks">The webhook definitions to add or update.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="WebhookRegistrationFailed">Thrown when an event recording the registration could not be appended.</exception>
    /// <exception cref="ManagedIdentityWebhookNotAllowed">The requested managed identity, scope or receiver is not approved.</exception>
    /// <exception cref="ObserverPinsMultipleGenerationsOfEventType">The webhook pins multiple generations of one type.</exception>
    /// <exception cref="EventTypeGenerationNotRegisteredForObserver">A pinned generation is not registered.</exception>
    internal async Task Add(EventStoreName eventStore, IEnumerable<WebhookDefinition> webhooks)
    {
        webhooks = webhooks.ToArray();

        // Validate the entire request before appending any registration changes.
        ValidateSigningModes(webhooks);
        ValidateManagedIdentities(eventStore, webhooks);
        await ValidatePins(eventStore, webhooks);
        await ValidateTransportOwnership(eventStore, webhooks);

        var eventSequence = grainFactory.GetSystemEventSequence(eventStore);
        var webhooksManager = grainFactory.GetGrain<Chronicle.Observation.Webhooks.IWebhooks>(eventStore);

        foreach (var webhook in webhooks)
        {
            var existingWebhooks = await webhooksManager.GetWebhookDefinitions();
            var existingWebhook = existingWebhooks.FirstOrDefault(w => w.Identifier.Value == webhook.Identifier);
            var chronicleWebhook = ResolveSigning(webhook, existingWebhook);
            var encryptedWebhook = EncryptWebhookSecrets(chronicleWebhook, existingWebhook?.Target.Authorization);
            var webhookKey = new WebhookKey(chronicleWebhook.Identifier, eventStore);

            var compareResult = await webhookDefinitionComparer.Compare(
                webhookKey,
                existingWebhook ?? encryptedWebhook,
                encryptedWebhook);

            if (compareResult.Result == WebhookDefinitionCompareResult.New)
            {
                var addedEvent = new WebhookAdded(
                    encryptedWebhook.Owner,
                    encryptedWebhook.EventSequenceId,
                    encryptedWebhook.EventTypes,
                    encryptedWebhook.Target.Url,
                    encryptedWebhook.Target.Headers,
                    encryptedWebhook.IsReplayable,
                    encryptedWebhook.IsActive)
                {
                    GenerationDelivery = encryptedWebhook.GenerationDelivery,
                    Signing = encryptedWebhook.Signing
                };

                await Append(eventSequence, webhook.Identifier, addedEvent);
                await AppendAuthorizationEvent(eventSequence, webhook.Identifier, encryptedWebhook.Target.Authorization);
            }
            else if (compareResult.Result == WebhookDefinitionCompareResult.Different && compareResult.ChangedProperties is not null)
            {
                await AppendDefinitionChanges(eventSequence, encryptedWebhook, compareResult.ChangedProperties);
            }

            if (existingWebhook is not null && encryptedWebhook.IsActive &&
                await webhooksManager.HasGoneRetiredObservers(encryptedWebhook.Identifier))
            {
                await Append(eventSequence, webhook.Identifier, new WebhookReregistered());
            }
        }
    }

    /// <summary>
    /// Removes a set of webhooks from an event store.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the webhooks belong to.</param>
    /// <param name="webhooks">The identifiers of the webhooks to remove.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="WebhookRegistrationFailed">Thrown when a removal could not be appended.</exception>
    /// <remarks>
    /// The removals are appended together rather than one at a time, so the order in which they land in the system
    /// event sequence relative to each other is no longer the order they appear in the request. Each removal targets
    /// its own event source - the webhook identifier - so per-stream ordering is unaffected, and observers partition by
    /// event source, so nothing observes the relative order of two different webhooks being removed.
    /// </remarks>
    internal async Task Remove(EventStoreName eventStore, IEnumerable<string> webhooks)
    {
        var eventSequence = grainFactory.GetSystemEventSequence(eventStore);
        await Task.WhenAll(webhooks.Select(webhookId => Append(eventSequence, webhookId, new WebhookRemoved())));
    }

    /// <summary>
    /// Tests whether an access token can be acquired from an OAuth authority.
    /// </summary>
    /// <param name="authority">The authority to acquire the token from.</param>
    /// <param name="clientId">The client identifier to authenticate with.</param>
    /// <param name="clientSecret">The client secret to authenticate with.</param>
    /// <param name="scope">The optional scope to request, empty for none.</param>
    /// <param name="eventStore">The event store, or null for global policy.</param>
    /// <returns>The <see cref="WebhookTestResult"/> of the attempt.</returns>
    internal async Task<WebhookTestResult> TestOAuthAuthorization(string authority, string clientId, string clientSecret, string scope = "", EventStoreName? eventStore = null)
    {
        var authorization = new OAuthAuthorization(
            new Authority(authority),
            new ClientId(clientId),
            new ClientSecret(clientSecret))
        {
            Scope = scope ?? string.Empty
        };

        try
        {
            var tokenInfo = await oauthClient.AcquireToken(authorization, eventStore);
            return new WebhookTestResult
            {
                Success = !string.IsNullOrEmpty(tokenInfo.AccessToken),
                ErrorMessage = string.IsNullOrEmpty(tokenInfo.AccessToken) ? "Failed to acquire access token" : string.Empty
            };
        }
        catch (Exception ex)
        {
            logger.ProbeFailed(ex);
            return new WebhookTestResult
            {
                Success = false,
                ErrorMessage = ex is WebhookTargetRejected ? ex.Message : "Unable to acquire OAuth access token."
            };
        }
    }

    /// <summary>
    /// Tests whether a webhook target can be reached.
    /// </summary>
    /// <param name="target">The webhook target to test.</param>
    /// <param name="eventStore">The event store, or null for global policy.</param>
    /// <returns>The <see cref="WebhookTestResult"/> of the attempt.</returns>
    internal async Task<WebhookTestResult> TestWebhook(Contracts.Observation.Webhooks.WebhookTarget target, EventStoreName? eventStore = null)
    {
        string? accessToken = null;

        if (target.Authorization?.Value2 is { } oAuthContract)
        {
            var oAuth = new OAuthAuthorization(
                new Authority(oAuthContract.Authority),
                new ClientId(oAuthContract.ClientId),
                new ClientSecret(oAuthContract.ClientSecret)) { Scope = oAuthContract.Scope };

            try
            {
                var tokenInfo = await oauthClient.AcquireToken(oAuth, eventStore);
                if (string.IsNullOrEmpty(tokenInfo.AccessToken))
                {
                    return new WebhookTestResult
                    {
                        Success = false,
                        ErrorMessage = "Failed to acquire OAuth access token."
                    };
                }

                accessToken = tokenInfo.AccessToken;
            }
            catch (Exception ex)
            {
                logger.ProbeFailed(ex);
                return new WebhookTestResult
                {
                    Success = false,
                    ErrorMessage = ex is WebhookTargetRejected ? ex.Message : "Unable to acquire OAuth access token."
                };
            }
        }

        var chronicleTarget = target.ToChronicle();
        var result = await webhookMediator.OnNext(
            eventStore,
            chronicleTarget,
            new Key(WebhookTestPartitionKey, ArrayIndexers.NoIndexers),
            [],
            accessToken,
            _webhookTestTimeout);

        if (result.IsSuccess)
        {
            return new WebhookTestResult { Success = true };
        }

        result.TryGetException(out var exception);
        return new WebhookTestResult
        {
            Success = false,
            ErrorMessage = exception is WebhookTargetRejected ? exception.Message : "Unable to connect to webhook endpoint."
        };
    }

    static void ValidateSigningModes(IEnumerable<WebhookDefinition> webhooks)
    {
        foreach (var webhook in webhooks)
        {
            if (webhook.Signing is not (Contracts.Observation.Webhooks.WebhookSigningMode.Unspecified or Contracts.Observation.Webhooks.WebhookSigningMode.Disabled or Contracts.Observation.Webhooks.WebhookSigningMode.Ed25519))
            {
                throw new WebhookSigningNotSupported(webhook.Signing);
            }
        }
    }

    static Concepts.Observation.Webhooks.WebhookDefinition ResolveSigning(WebhookDefinition webhook, Concepts.Observation.Webhooks.WebhookDefinition? existing)
    {
        var definition = webhook.ToChronicle();
        return webhook.Signing == Contracts.Observation.Webhooks.WebhookSigningMode.Unspecified && existing is not null
            ? definition with { Signing = existing.Signing }
            : definition;
    }

    void ValidateManagedIdentities(EventStoreName eventStore, IEnumerable<WebhookDefinition> webhooks)
    {
        foreach (var webhook in webhooks)
        {
            var target = webhook.ToChronicle().Target;
            if (target.Authorization.IsT4 && targetPolicy?.CheckManagedIdentity(target.Authorization.AsT4, target.Url, eventStore).IsAllowed != true)
            {
                throw new ManagedIdentityWebhookNotAllowed();
            }
        }
    }

    async Task ValidateTransportOwnership(EventStoreName eventStore, IEnumerable<WebhookDefinition> webhooks)
    {
        var namespaces = await grainFactory.GetGrain<INamespaces>(eventStore).GetAll();
        foreach (var webhook in webhooks.Where(_ => _.IsActive && !_.IsInactive))
        {
            foreach (var @namespace in namespaces)
            {
                var key = new ObserverKey(webhook.Identifier, eventStore, @namespace, webhook.EventSequenceId);
                if (await IsServedByConnectedClient(key))
                {
                    throw new ObserverServedByAnotherTransport(key);
                }
            }
        }
    }

    async Task<bool> IsServedByConnectedClient(ObserverKey key)
    {
        var subscription = await grainFactory.GetGrain<IObserver>(key).GetSubscription();
        if (subscription.IsServedByConnectedClient)
        {
            return true;
        }

        var owningSubscription = await ObserverTransportSubscriptions.OnOtherSequence(storage, grainFactory, key);
        return owningSubscription?.IsServedByConnectedClient == true;
    }

    async Task AppendDefinitionChanges(
        IEventSequence eventSequence,
        Concepts.Observation.Webhooks.WebhookDefinition webhook,
        WebhookDefinitionChangedProperties changedProperties)
    {
        await AppendGenerationChanges(eventSequence, webhook, changedProperties);
        var authorizationCleared = changedProperties.AuthorizationChanged && webhook.Target.Authorization.IsT3;
        if (authorizationCleared)
        {
            // Clear before any retarget so the previous credential is never sent to a new receiver.
            await Append(eventSequence, webhook.Identifier, new AuthorizationClearedForWebhook());
        }

        if (changedProperties.TargetUrlChanged)
        {
            await Append(eventSequence, webhook.Identifier, new TargetUrlSetForWebhook(webhook.Target.Url));
        }
        if (changedProperties.TargetHeadersChanged)
        {
            await Append(eventSequence, webhook.Identifier, new TargetHeadersSetForWebhook(webhook.Target.Headers));
        }
        if (changedProperties.AuthorizationChanged && !authorizationCleared)
        {
            await AppendAuthorizationEvent(eventSequence, webhook.Identifier, webhook.Target.Authorization);
        }
        if (changedProperties.SigningChanged)
        {
            await Append(eventSequence, webhook.Identifier, new SigningSetForWebhook(webhook.Signing));
        }
    }

    async Task ValidatePins(EventStoreName eventStore, IEnumerable<WebhookDefinition> webhooks)
    {
        foreach (var webhook in webhooks.Where(_ => _.GenerationDelivery == Contracts.Observation.EventGenerationDelivery.Pinned))
        {
            await ValidatePins(eventStore, webhook);
        }
    }

    async Task ValidatePins(EventStoreName eventStore, WebhookDefinition webhook)
    {
        var pins = webhook.EventTypes.Select(_ => _.ToChronicle()).ToArray();
        var duplicate = pins.GroupBy(_ => _.Id).FirstOrDefault(_ => _.Select(pin => pin.Generation).Distinct().Count() > 1);
        if (duplicate is not null)
        {
            throw new ObserverPinsMultipleGenerationsOfEventType(duplicate.Key);
        }

        var eventTypes = storage.GetEventStore(eventStore).EventTypes;
        foreach (var pin in pins)
        {
            if (!await eventTypes.HasFor(pin.Id, pin.Generation) || !(await eventTypes.GetDefinition(pin.Id)).Generations.Any(_ => _.Generation == pin.Generation))
            {
                throw new EventTypeGenerationNotRegisteredForObserver(pin);
            }
        }
    }

    async Task AppendGenerationChanges(
        IEventSequence eventSequence,
        Concepts.Observation.Webhooks.WebhookDefinition webhook,
        WebhookDefinitionChangedProperties changedProperties)
    {
        if (changedProperties.GenerationDeliveryChanged)
        {
            await Append(eventSequence, webhook.Identifier, new GenerationDeliverySetForWebhook(webhook.GenerationDelivery, webhook.EventTypes));
        }
        else if (changedProperties.EventTypesChanged)
        {
            await Append(eventSequence, webhook.Identifier, new EventTypesSetForWebhook(webhook.EventTypes));
        }
    }

    /// <summary>
    /// Encrypts the secrets of a webhook, reusing what is stored for the secrets that have not changed.
    /// </summary>
    /// <remarks>
    /// Encrypting the same secret twice gives two different texts, so an unchanged secret has to keep its stored
    /// text for the definition to compare as unchanged.
    /// </remarks>
    /// <param name="definition">The definition holding the secrets as registered.</param>
    /// <param name="stored">The stored authorization, or null when the webhook is not registered yet.</param>
    /// <returns>The definition with its secrets encrypted.</returns>
    Concepts.Observation.Webhooks.WebhookDefinition EncryptWebhookSecrets(
        Concepts.Observation.Webhooks.WebhookDefinition definition,
        WebhookAuthorization? stored)
    {
        var encryptedAuthorization = definition.Target.Authorization.Match(
            basic => (WebhookAuthorization)new BasicAuthorization(
                basic.Username,
                new Password(EncryptSecret(basic.Password.Value, stored?.IsT0 == true ? stored.AsT0.Password.Value : null))),
            bearer => (WebhookAuthorization)new BearerTokenAuthorization(
                new Token(EncryptSecret(bearer.Token.Value, stored?.IsT1 == true ? stored.AsT1.Token.Value : null))),
            oauth => (WebhookAuthorization)new OAuthAuthorization(
                oauth.Authority,
                oauth.ClientId,
                new ClientSecret(EncryptSecret(oauth.ClientSecret.Value, stored?.IsT2 == true ? stored.AsT2.ClientSecret.Value : null))) { Scope = oauth.Scope },
            none => WebhookAuthorization.None,
            managedIdentity => (WebhookAuthorization)managedIdentity);

        var encryptedTarget = new Concepts.Observation.Webhooks.WebhookTarget(
            definition.Target.Url,
            encryptedAuthorization,
            definition.Target.Headers);

        return definition with { Target = encryptedTarget };
    }

    string EncryptSecret(string secret, string? stored)
    {
        var encrypted = encryption.Encrypt(secret);

        // A secret stored under another certificate is written again, so it moves to the active one before the other is retired.
        return stored is not null && Security.Encryption.IsProtectedBySameCertificate(stored, encrypted) && Holds(stored, secret)
            ? stored
            : encrypted;
    }

    bool Holds(string stored, string secret)
    {
        try
        {
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(encryption.Decrypt(stored)),
                Encoding.UTF8.GetBytes(secret));
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            // A stored value that cannot be read is replaced by the registered one.
            return false;
        }
    }

    async Task AppendAuthorizationEvent(IEventSequence eventSequence, string webhookId, WebhookAuthorization authorization)
    {
        await authorization.Match(
            basic => Append(eventSequence, webhookId, new BasicAuthorizationSetForWebhook(basic.Username, basic.Password)),
            bearer => Append(eventSequence, webhookId, new BearerTokenAuthorizationSetForWebhook(bearer.Token)),
            oauth => AppendOAuth(eventSequence, webhookId, oauth),
            none => Task.CompletedTask,
            managedIdentity => Append(eventSequence, webhookId, new ManagedIdentityAuthorizationSetForWebhook(managedIdentity.ClientId, managedIdentity.Scope)));
    }

    async Task AppendOAuth(IEventSequence sequence, string webhookId, OAuthAuthorization oauth)
    {
        var authorization = new OAuthAuthorizationSetForWebhook(oauth.Authority, oauth.ClientId, oauth.ClientSecret);
        if (string.IsNullOrEmpty(oauth.Scope))
        {
            await Append(sequence, webhookId, authorization);
            return;
        }

        var events = new EventToAppend[]
        {
            new(
                EventSourceType.Default,
                webhookId,
                EventStreamType.All,
                EventStreamId.Default,
                typeof(OAuthAuthorizationSetForWebhook).GetEventType(),
                [],
                new JsonObject { ["authority"] = oauth.Authority.Value, ["clientId"] = oauth.ClientId.Value, ["clientSecret"] = oauth.ClientSecret.Value }),
            new(
                EventSourceType.Default,
                webhookId,
                EventStreamType.All,
                EventStreamId.Default,
                typeof(OAuthScopeSetForWebhook).GetEventType(),
                [],
                new JsonObject { ["scope"] = oauth.Scope })
        };
        var result = await sequence.AppendMany(events, CorrelationId.New(), [], Identity.System, new ConcurrencyScopes(new Dictionary<EventSourceId, ConcurrencyScope>()));
        if (!result.IsSuccess)
        {
            throw new WebhookRegistrationFailed(webhookId, typeof(OAuthScopeSetForWebhook));
        }
    }

    /// <summary>
    /// Appends an event recording part of a webhook registration, failing the registration when the append fails.
    /// </summary>
    /// <remarks>
    /// A registration is a series of appends, and a failed one is not an exception from the event sequence but a
    /// failed result. Ignoring it reported the registration as complete with only part of it stored - a webhook
    /// without its authorization, for instance.
    /// </remarks>
    /// <param name="eventSequence">The <see cref="IEventSequence"/> to append to.</param>
    /// <param name="webhookId">The identifier of the webhook, used as event source.</param>
    /// <param name="event">The event to append.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="WebhookRegistrationFailed">Thrown when the append did not succeed.</exception>
    async Task Append(IEventSequence eventSequence, string webhookId, object @event)
    {
        var result = await eventSequence.Append(webhookId, @event);
        if (!result.IsSuccess)
        {
            throw new WebhookRegistrationFailed(webhookId, @event.GetType());
        }
    }
}
