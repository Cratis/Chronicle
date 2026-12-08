// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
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
    readonly ObserverManager<INotifyWebhookDefinitionsChanged> _definitionObservers = new(TimeSpan.FromDays(365 * 4), logger);
    WebhookDefinition? _definitionBeforeUnfinishedChange;

    /// <inheritdoc/>
    public async Task SetDefinition(WebhookDefinition definition)
    {
        var key = WebhookKey.Parse(this.GetPrimaryKeyString());
        logger.SettingDefinition(key.WebhookId);

        // The definition whose effects last ran. A change that was written but not finished keeps it, so a retry still applies the effects.
        var previousDefinition = _definitionBeforeUnfinishedChange ??= State;
        var compareResult = await webhookDefinitionComparer.Compare(key, previousDefinition, definition);
        var changeExpected = compareResult.Result == WebhookDefinitionCompareResult.Different;

        await WriteDefinition(key, definition, previousDefinition, changeExpected);

        if (changeExpected)
        {
            logger.WebhookHasChanged(key.WebhookId);
            await _definitionObservers.Notify(notifier => notifier.OnWebhookDefinitionsChanged());
            if (compareResult.ChangedProperties is { SigningChanged: true, AffectsDeliveredEvents: false }) return;

            var namespaceNames = (await GrainFactory.GetGrain<INamespaces>(key.EventStore).GetAll()).ToList();

            // Schedule replay as a separate grain turn so that SetDefinition() returns immediately,
            // keeping registration fast and replay as a separate concern.
            if (options.Value.Observers.ReplayOnDefinitionChange)
            {
                this.ScheduleInSeparateTurnWithLease(() => ReplayForAllNamespaces(key, namespaceNames), TimeSpan.Zero, DelayDeactivation);
            }
            else
            {
                await AddReplayRecommendationForAllNamespaces(key, namespaceNames, definition);
            }
        }

        _definitionBeforeUnfinishedChange = null;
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
        _definitionBeforeUnfinishedChange = null;
        return ClearStateAsync();
    }

    async Task WriteDefinition(WebhookKey key, WebhookDefinition definition, WebhookDefinition previousDefinition, bool changeExpected)
    {
        State = definition;
        try
        {
            await WriteStateAsync();
        }
        catch (Exception exception)
        {
            if (await ReloadAfterFailedWrite(previousDefinition) && changeExpected && await HasCommitted(key, definition))
            {
                logger.DefinitionCommittedDespiteWriteFailure(key.WebhookId, exception);
                return; // continue SetDefinition as a successful write
            }

            throw;
        }
    }

    async Task<bool> ReloadAfterFailedWrite(WebhookDefinition previousDefinition)
    {
        State = previousDefinition;
        try
        {
            // The save may have committed before reporting failure. Reload before the next comparison.
            await ReadStateAsync();
            return true;
        }
        catch (Exception)
        {
            // Keep the previous definition in memory: it is the last definition whose effects ran, so a
            // retry compares against it and finishes the change.
            State = previousDefinition;
            return false;
        }
    }

    async Task<bool> HasCommitted(WebhookKey key, WebhookDefinition candidate)
    {
        // The reload makes a retry look unchanged, so a candidate that matches it committed and must be finished now.
        try
        {
            return (await webhookDefinitionComparer.Compare(key, State, candidate)).Result == WebhookDefinitionCompareResult.Same;
        }
        catch (Exception)
        {
            return false;
        }
    }

    async Task ReplayForAllNamespaces(WebhookKey key, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        foreach (var @namespace in namespaces)
        {
            try
            {
                logger.AutoReplayingWebhook(key.WebhookId, @namespace);
                var observer = GrainFactory.GetGrain<IObserver>(new ObserverKey(key.WebhookId, key.EventStore, @namespace, State.EventSequenceId));
                if (await observer.Replay() != JobId.NotSet)
                {
                    continue;
                }

                logger.AutomaticReplayNotStarted(key.WebhookId, @namespace);
            }
            catch (Exception exception)
            {
                logger.AutomaticReplayFailed(key.WebhookId, @namespace, exception);
            }

            await RecommendReplayAfterFailure(key, @namespace);
        }
    }

    async Task RecommendReplayAfterFailure(WebhookKey key, EventStoreNamespaceName @namespace)
    {
        try
        {
            await AddReplayRecommendation(key, @namespace, State);
        }
        catch (Exception exception)
        {
            logger.FailedToRecommendReplay(key.WebhookId, @namespace, exception);
        }
    }

    async Task AddReplayRecommendationForAllNamespaces(WebhookKey key, IEnumerable<EventStoreNamespaceName> namespaces, WebhookDefinition definition)
    {
        foreach (var @namespace in namespaces)
        {
            await AddReplayRecommendation(key, @namespace, definition);
        }
    }

    async Task AddReplayRecommendation(WebhookKey key, EventStoreNamespaceName @namespace, WebhookDefinition definition)
    {
        var recommendations =
            GrainFactory.GetRecommendationsManager(new EventStoreAndNamespace(key.EventStore, @namespace));

        await recommendations.Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
            "Webhook definition has changed.",
            new()
            {
                ObserverId = key.WebhookId,
                ObserverKey = new(key.WebhookId, key.EventStore, @namespace, State.EventSequenceId),
                ChangeId = DefinitionChangeIdentity.For(definition),
                Reasons = [new WebhookDefinitionChangedReplayCandidateReason()]
            });
    }
}
