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
    WebhookDefinition? _lastNotifiedDefinition;
    WebhookDefinition? _latestReplayDefinition;
    string? _latestReplayCoveredIdentity;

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

        // From here until the change has finished, a retry must still compare against the definition whose effects last ran.
        _unfinishedChangeBaseline = baseline;

        // Subscribers may have been told about a definition other than the one being set (an unfinished change), so tell them again.
        // A new webhook has no stored definition: its default state is not a definition anyone was told about.
        var toldDefinition = _lastNotifiedDefinition ?? (compareResult.Result == WebhookDefinitionCompareResult.New ? null : previousState);
        var subscribersBehind = toldDefinition is not null && !IsSameDefinition(toldDefinition, definition);
        if (compareResult.Result == WebhookDefinitionCompareResult.Different || subscribersBehind)
        {
            logger.WebhookHasChanged(key.WebhookId);

            // Counted as told before the call: a notification that was sent but not acknowledged is assumed delivered.
            _lastNotifiedDefinition = definition;
            await _definitionObservers.Notify(notifier => notifier.OnWebhookDefinitionsChanged());
            if (compareResult.Result != WebhookDefinitionCompareResult.Different || compareResult.ChangedProperties is { AffectsDeliveredEvents: false } and ({ SigningChanged: true } or { AuthorizationAdded: true }))
            {
                // Added authorization schedules no replay, so the latest one covers this definition too when it covered the previous one.
                if (_latestReplayCoveredIdentity is not null && compareResult.ChangedProperties?.AuthorizationAdded == true &&
                    _latestReplayCoveredIdentity == ReplayIdentity(previousState))
                {
                    _latestReplayCoveredIdentity = ReplayIdentity(definition);
                }

                _unfinishedChangeBaseline = null;
                return;
            }

            var namespaceNames = (await GrainFactory.GetGrain<INamespaces>(key.EventStore).GetAll()).ToList();

            // Schedule replay as a separate grain turn so that SetDefinition() returns immediately,
            // keeping registration fast and replay as a separate concern.
            if (options.Value.Observers.ReplayOnDefinitionChange)
            {
                var changeId = DefinitionChangeIdentity.For(definition);
                _latestReplayDefinition = definition;
                _latestReplayCoveredIdentity = ReplayIdentity(definition);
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
    public async Task Remove()
    {
        await ClearStateAsync();

        // Only a confirmed deletion drops what a retry of an unfinished change depends on.
        _unfinishedChangeBaseline = null;
        _lastNotifiedDefinition = null;
        _latestReplayDefinition = null;
        _latestReplayCoveredIdentity = null;
    }

    /// <summary>
    /// Gets the identity a pending replay is superseded by: the definition's change identity, regardless of signing.
    /// </summary>
    /// <param name="definition">The <see cref="WebhookDefinition"/> to identify.</param>
    /// <returns>The identity of the definition as far as replaying it is concerned.</returns>
    /// <remarks>A signing-only update schedules no replay, so it must not supersede the one pending for the delivered definition.</remarks>
    static string ReplayIdentity(WebhookDefinition definition) =>
        DefinitionChangeIdentity.For(definition with { Signing = WebhookSigningMode.None });

    static TimeSpan ReplayBackoff(int attempt) =>
        TimeSpan.FromMilliseconds(Math.Min(_maxReplayBackoff.TotalMilliseconds, _initialReplayBackoff.TotalMilliseconds * Math.Pow(2, attempt)));

    /// <summary>
    /// Checks whether two definitions are the same, regardless of header order.
    /// </summary>
    /// <param name="first">The first <see cref="WebhookDefinition"/>.</param>
    /// <param name="second">The second <see cref="WebhookDefinition"/>.</param>
    /// <returns>True if they are the same; false otherwise.</returns>
    /// <remarks>The default state of a webhook that was never stored has no target, and is never the same as a definition.</remarks>
    static bool IsSameDefinition(WebhookDefinition first, WebhookDefinition second)
    {
        if (first.Target is null || second.Target is null)
        {
            return false;
        }

        return first.Signing == second.Signing && DefinitionChangeIdentity.For(WithOrderedHeaders(first)) == DefinitionChangeIdentity.For(WithOrderedHeaders(second));
    }

    /// <summary>
    /// Gets the definition with its target headers in a fixed order.
    /// </summary>
    /// <param name="definition">The <see cref="WebhookDefinition"/> to order.</param>
    /// <returns>The definition with ordered headers.</returns>
    /// <remarks>A store may hand headers back in another order than they were written in, which must not read as a different definition.</remarks>
    static WebhookDefinition WithOrderedHeaders(WebhookDefinition definition) =>
        definition with
        {
            Target = definition.Target with
            {
                Headers = definition.Target.Headers.OrderBy(_ => _.Key, StringComparer.Ordinal).ToDictionary(_ => _.Key, _ => _.Value)
            }
        };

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
            // Start from the previous definition, so a store with no row to read back leaves that, not the candidate.
            State = previousState;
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

    /// <summary>
    /// Checks whether a pending replay is superseded by the definition that is now stored.
    /// </summary>
    /// <param name="pending">The <see cref="WebhookDefinition"/> the replay is pending for.</param>
    /// <returns>True if it is superseded; false otherwise.</returns>
    bool IsReplaySuperseded(WebhookDefinition pending)
    {
        var coveredIdentity = ReferenceEquals(pending, _latestReplayDefinition) ? _latestReplayCoveredIdentity : ReplayIdentity(pending);
        return ReplayIdentity(State) != coveredIdentity;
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
        if (IsReplaySuperseded(definition))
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
        DefinitionChangeReplay result;
        try
        {
            result = await observer.ReplayForDefinitionChange(new(changeId, definition.EventTypes.Select(_ => _.Id).ToArray(), false, definition.GenerationDelivery, definition.IsReplayable));
        }
        catch (Exception exception)
        {
            // An exception thrown from a timer callback is swallowed by Orleans, so the replay would be lost silently.
            if (attempt < MaxReplayAttempts)
            {
                logger.RetryingReplayAfterFailure(key.WebhookId, @namespace, exception);
                this.ScheduleInSeparateTurn(() => ReplayWhenSubscribed(key, @namespace, definition, changeId, attempt + 1), ReplayBackoff(attempt));
                return;
            }

            try
            {
                logger.ReplayFailedRecommending(key.WebhookId, @namespace, exception);
                await AddReplayRecommendation(key, @namespace, definition);
            }
            catch (Exception recommendationException)
            {
                logger.FailedToCompleteReplayRecommendation(key.WebhookId, key.EventStore, @namespace, recommendationException);
                throw;
            }

            return;
        }

        switch (result.Outcome)
        {
            case DefinitionChangeReplayOutcome.SubscriptionDoesNotMatch:
            case DefinitionChangeReplayOutcome.ReplacingEarlierReplay:
                if (attempt < MaxReplayAttempts)
                {
                    this.ScheduleInSeparateTurn(() => ReplayWhenSubscribed(key, @namespace, definition, changeId, attempt + 1), ReplayBackoff(attempt));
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
