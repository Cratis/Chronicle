// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Replaying;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.Providers;
using Orleans.Utilities;

namespace Cratis.Chronicle.Observation.Webhooks;

/// <summary>
/// Represents an implementation of <see cref="IWebhook"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="Webhook"/> class.
/// </remarks>
/// <param name="webhookDefinitionComparer"><see cref="IWebhookDefinitionComparer"/> for comparing projection definitions.</param>
/// <param name="options"><see cref="IOptions{ChronicleOptions}"/> for accessing Chronicle configuration.</param>
/// <param name="logger">Logger for logging.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.Webhooks)]
public class Webhook(
    IWebhookDefinitionComparer webhookDefinitionComparer,
    IOptions<ChronicleOptions> options,
    ILogger<Webhook> logger) : Grain<WebhookDefinition>, IWebhook
{
    const int MaxReplayAttempts = 20;
    static readonly TimeSpan _initialReplayBackoff = TimeSpan.FromMilliseconds(250);
    static readonly TimeSpan _maxReplayBackoff = TimeSpan.FromSeconds(5);

    readonly ObserverManager<INotifyWebhookDefinitionsChanged> _definitionObservers = new(TimeSpan.FromDays(365 * 4), logger);
    WebhookDefinition? _unfinishedChangeBaseline;

    /// <inheritdoc/>
    public async Task SetDefinition(WebhookDefinition definition)
    {
        var key = WebhookKey.Parse(this.GetPrimaryKeyString());
        logger.SettingDefinition(key.WebhookId);
        var previousState = State;

        // The definition whose effects last ran. A change that was stored but not finished keeps it, so a retry still applies its effects.
        var baseline = _unfinishedChangeBaseline ?? previousState;
        var compareResult = await webhookDefinitionComparer.Compare(key, baseline, definition);

        await WriteDefinition(definition, previousState, baseline);

        // Subscribers may have been told about an unfinished change, so moving off it must tell them again, even back to the baseline.
        var unfinishedChangeMoved = _unfinishedChangeBaseline is not null && !IsSameDefinition(previousState, definition);
        if (compareResult.Result == WebhookDefinitionCompareResult.Different || unfinishedChangeMoved)
        {
            logger.WebhookHasChanged(key.WebhookId);
            await _definitionObservers.Notify(notifier => notifier.OnWebhookDefinitionsChanged());
            if (compareResult.Result != WebhookDefinitionCompareResult.Different || compareResult.ChangedProperties is { SigningChanged: true, AffectsDeliveredEvents: false })
            {
                _unfinishedChangeBaseline = null;
                return;
            }

            var namespaceNames = (await GrainFactory.GetGrain<INamespaces>(key.EventStore).GetAll()).ToList();

            // Schedule replay as a separate grain turn so that SetDefinition() returns immediately,
            // keeping registration fast and replay as a separate concern.
            if (options.Value.Observers.ReplayOnDefinitionChange)
            {
                var changeId = DefinitionChangeIdentity.For(definition);
                this.ScheduleInSeparateTurn(() => ReplayForAllNamespaces(key, namespaceNames, definition, changeId));
            }
            else
            {
                await AddReplayRecommendationForAllNamespaces(key, namespaceNames, definition);
            }
        }

        _unfinishedChangeBaseline = null;
    }

    /// <inheritdoc/>
    public Task<WebhookDefinition> GetDefinition() => Task.FromResult(State);

    /// <inheritdoc/>
    public Task SubscribeDefinitionsChanged(INotifyWebhookDefinitionsChanged subscriber)
    {
        _definitionObservers.Subscribe(subscriber, subscriber);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task UnsubscribeDefinitionsChanged(INotifyWebhookDefinitionsChanged subscriber)
    {
        _definitionObservers.Unsubscribe(subscriber);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Remove()
    {
        _unfinishedChangeBaseline = null;
        return ClearStateAsync();
    }

    /// <summary>
    /// Gets the identity a pending replay is superseded by: the definition's change identity, regardless of signing.
    /// </summary>
    /// <param name="definition">The <see cref="WebhookDefinition"/> to identify.</param>
    /// <returns>The identity of the definition as far as replaying it is concerned.</returns>
    /// <remarks>A signing-only update schedules no replay, so it must not supersede the one pending for the delivered definition.</remarks>
    static string ReplayIdentity(WebhookDefinition definition) =>
        DefinitionChangeIdentity.For(definition with { Signing = WebhookSigningMode.None });

    static bool IsSameDefinition(WebhookDefinition first, WebhookDefinition second) =>
        first.Signing == second.Signing && DefinitionChangeIdentity.For(first) == DefinitionChangeIdentity.For(second);

    async Task WriteDefinition(WebhookDefinition definition, WebhookDefinition previousState, WebhookDefinition baseline)
    {
        State = definition;
        try
        {
            await WriteStateAsync();
        }
        catch (Exception)
        {
            await SettleFailedWrite(definition, previousState, baseline);
            throw;
        }
    }

    async Task SettleFailedWrite(WebhookDefinition definition, WebhookDefinition previousState, WebhookDefinition baseline)
    {
        try
        {
            // The write may have committed before it reported failure: only a stored definition counts as committed.
            await ReadStateAsync();
            if (IsSameDefinition(State, definition))
            {
                _unfinishedChangeBaseline = baseline;
            }
        }
        catch (Exception)
        {
            // Keep the original write error, never serve the unpersisted candidate, and let a fresh activation reload.
            State = previousState;
            DeactivateOnIdle();
        }
    }

    async Task ReplayForAllNamespaces(WebhookKey key, IEnumerable<EventStoreNamespaceName> namespaces, WebhookDefinition definition, string changeId)
    {
        foreach (var @namespace in namespaces)
        {
            await ReplayWhenSubscribed(key, @namespace, definition, changeId, 0);
        }
    }

    async Task ReplayWhenSubscribed(WebhookKey key, EventStoreNamespaceName @namespace, WebhookDefinition definition, string changeId, int attempt)
    {
        // A later definition has been set: it scheduled its own replay, which covers this change too.
        if (ReplayIdentity(State) != ReplayIdentity(definition))
        {
            return;
        }

        // An inactive webhook is never subscribed, so the observer could never match; recommend instead.
        if (!definition.IsActive)
        {
            await AddReplayRecommendation(key, @namespace, definition);
            return;
        }

        var observer = GrainFactory.GetGrain<IObserver>(new ObserverKey(key.WebhookId, key.EventStore, @namespace, State.EventSequenceId));

        // The observer checks, in its own turn, that it is subscribed for this definition before replaying for this change.
        var result = await observer.ReplayForDefinitionChange(new(changeId, definition.EventTypes.Select(_ => _.Id).ToArray(), false, definition.GenerationDelivery, definition.IsReplayable));
        switch (result.Outcome)
        {
            case DefinitionChangeReplayOutcome.SubscriptionDoesNotMatch:
            case DefinitionChangeReplayOutcome.ReplacingEarlierReplay:
                if (attempt < MaxReplayAttempts)
                {
                    var delay = TimeSpan.FromMilliseconds(Math.Min(_maxReplayBackoff.TotalMilliseconds, _initialReplayBackoff.TotalMilliseconds * Math.Pow(2, attempt)));
                    this.ScheduleInSeparateTurn(() => ReplayWhenSubscribed(key, @namespace, definition, changeId, attempt + 1), delay);
                    return;
                }

                await AddReplayRecommendation(key, @namespace, definition);
                break;
            case DefinitionChangeReplayOutcome.Refused:
                await AddReplayRecommendation(key, @namespace, definition);
                break;
            case DefinitionChangeReplayOutcome.NotReplayable:
                break;
            default:
                logger.AutoReplayingWebhook(key.WebhookId, @namespace);
                break;
        }
    }

    async Task AddReplayRecommendation(WebhookKey key, EventStoreNamespaceName @namespace, WebhookDefinition definition) =>
        await GrainFactory.GetRecommendationsManager(new EventStoreAndNamespace(key.EventStore, @namespace)).Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
            "Webhook definition has changed.",
            new()
            {
                ObserverId = key.WebhookId,
                ObserverKey = new(key.WebhookId, key.EventStore, @namespace, State.EventSequenceId),
                ChangeId = DefinitionChangeIdentity.For(definition),
                Reasons = [new WebhookDefinitionChangedReplayCandidateReason()]
            });

    async Task AddReplayRecommendationForAllNamespaces(WebhookKey key, IEnumerable<EventStoreNamespaceName> namespaces, WebhookDefinition definition)
    {
        foreach (var @namespace in namespaces)
        {
            await AddReplayRecommendation(key, @namespace, definition);
        }
    }
}
