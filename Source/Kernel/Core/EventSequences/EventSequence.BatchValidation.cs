// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.EventSources;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    /// <summary>
    /// Reads, in one go per constraint, what the persisted indexes say about every value the batch claims.
    /// </summary>
    /// <param name="contexts">The <see cref="ConstraintValidationContext">contexts</see> of the prepared events.</param>
    /// <param name="batchClaims">The <see cref="ConstraintBatchClaims"/> keeping the answers for validation.</param>
    /// <returns>Awaitable task.</returns>
    static async Task ReadPersistedConstraintClaims(List<ConstraintValidationContext> contexts, ConstraintBatchClaims batchClaims)
    {
        // A single event gains nothing from reading ahead; it validates against storage directly.
        if (contexts.Count < 2) return;

        foreach (var validator in contexts.SelectMany(context => context.Validators).OfType<UniqueConstraintValidator>().Distinct())
        {
            await validator.ReadPersistedClaims(contexts, batchClaims);
        }
    }

    static bool IsCausedByErasedKey(Exception exception)
    {
        // The refusal carries the erasure that caused it. When a new key is allowed, or when the erasure could not be
        // read, a later attempt can succeed, so neither counts.
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is EncryptionKeyErased { Erasure.NewKeyAllowed: false }) return true;
        }

        return false;
    }

    async Task<AppendManyResult> AppendManyValidated(
        IEnumerable<EventToAppend> events,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        ConcurrencyScopes concurrencyScopes,
        Occurrences.EffectReceipt? effectReceipt = null,
        ScheduledAppendBatch? schedules = null)
        => await AppendManyValidated(events, correlationId, causation, causedBy, new ConcurrencyScopeConjunctions(concurrencyScopes.Scopes.Select(_ => (_.Key, _.Value, (uint?)null))), effectReceipt, concurrencyScopes, schedules);

    async Task<AppendManyResult> AppendManyValidated(
        IEnumerable<EventToAppend> events,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        ConcurrencyScopeConjunctions concurrencyScopes,
        Occurrences.EffectReceipt? effectReceipt = null,
        ConcurrencyScopes? legacyScopes = null,
        ScheduledAppendBatch? schedules = null)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        using var span = activitySource.AppendMany();
        span?.Activity?.Tag(_eventSequenceKey.EventStore);
        span?.Activity?.Tag(_eventSequenceKey.Namespace);
        span?.Activity?.Tag(_eventSequenceKey.EventSequenceId);
        try
        {
            await EnsureNamespaceForAppend();
            var result = await AppendManyValidatedCore(events, correlationId, causation, causedBy, concurrencyScopes, effectReceipt, legacyScopes, schedules);
            span?.Activity?.RecordAppendOutcome(result);
            return result;
        }
        catch (Exception ex)
        {
            span?.Activity?.RecordFailure(ex);
            throw;
        }
        finally
        {
            _metrics?.AppendDuration(System.Diagnostics.Stopwatch.GetElapsedTime(started), _eventSequenceKey.EventSequenceId);
        }
    }

    async Task<AppendManyResult> AppendManyValidatedCore(
        IEnumerable<EventToAppend> events,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        ConcurrencyScopeConjunctions concurrencyScopes,
        Occurrences.EffectReceipt? effectReceipt,
        ConcurrencyScopes? legacyScopes,
        ScheduledAppendBatch? schedules = null)
    {
        try
        {
            if (effectReceipt is not null)
            {
                var existing = await FindEffectReceipt(effectReceipt, correlationId);
                if (existing is not null) return existing;
                ValidateEffectReceipt(effectReceipt);
            }

            await RefreshConstraintsIfChanged();
            events = events as IList<EventToAppend> ?? events.ToList();
            if (await RefusedByPendingConstraintIndex(events.Select(@event => @event.EventType.Id).ToList()))
            {
                return new AppendManyResult { CorrelationId = correlationId, Errors = [AppendError.ConstraintIndexUnavailable] };
            }

            // Share batch claims so events cannot both claim the same unique value before indexes update.
            var batchClaims = new ConstraintBatchClaims();
            var getValidAndCompliantEvents = await ValidateBatchEvents(events, correlationId, batchClaims);

            var failedEvents = getValidAndCompliantEvents.Where(eventAndResult => !eventAndResult.Result.IsSuccess).ToList();

            if (failedEvents.Count != 0)
            {
                return new()
                {
                    CorrelationId = correlationId,
                    ConstraintViolations = failedEvents.SelectMany(r => r.Result.GetError().ConstraintViolations).ToImmutableList(),
                    Errors = failedEvents.SelectMany(r => r.Result.GetError().Errors).ToImmutableList(),
                    RefusedByErasedKey = failedEvents.Exists(r => r.Result.GetError().RefusedByErasedKey)
                };
            }

            using var concurrencyCheck = legacyScopes is null ? BeginConcurrencyValidation(concurrencyScopes) : BeginConcurrencyValidation(legacyScopes);
            var concurrencyViolations = legacyScopes is null ? await ConcurrencyValidator.Validate(concurrencyScopes) : await ConcurrencyValidator.Validate(legacyScopes);
            if (concurrencyViolations.Any())
            {
                return AppendManyResult.Failed(correlationId, concurrencyViolations).ReportingConcurrencyCheck(concurrencyScopes.ShouldAllBeValidated);
            }

            var identity = await IdentityStorage.GetFor(causedBy.WithoutDuplicates());
            var validatedEvents = getValidAndCompliantEvents.ConvertAll(eventAndResult =>
            {
                var (compliantEvent, compliantContent, constraintContext) = eventAndResult.Result.GetResult();
                return (eventAndResult.Event, CompliantEvent: compliantEvent, CompliantContent: compliantContent, ConstraintContext: constraintContext);
            });

            var appendManyResult = await AppendManyToStorage(validatedEvents, correlationId, causation, identity, effectReceipt, schedules);
            return appendManyResult.ReportingConcurrencyCheck(concurrencyScopes.ShouldAllBeValidated);
        }
        catch (Exception ex) when (_namespaceAppendStorage is null)
        {
            System.Diagnostics.Activity.Current?.RecordFailure(ex);
            logger.ErrorAppendingMany(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, ex);
            return new AppendManyResult
            {
                CorrelationId = correlationId,
                Errors = [new AppendError(ex.Message)],
                RefusedByErasedKey = IsCausedByErasedKey(ex)
            };
        }
    }

    async Task<List<(EventToAppend Event, Result<(ExpandoObject CompliantEvent, JsonObject CompliantContent, ConstraintValidationContext ConstraintValidationContext), AppendResult> Result)>> ValidateBatchEvents(
        IEnumerable<EventToAppend> events,
        CorrelationId correlationId,
        ConstraintBatchClaims batchClaims,
        List<ProtectedValueUse>?[]? keyUses = null)
    {
        // Prepare every event first, then read the constraint indexes for the whole batch at once, then validate the
        // constraints of each event in order - the order is what lets earlier events' claims in the batch be seen by
        // later ones. Validating each event against storage on its own costs one round trip per event and constraint.
        List<(EventToAppend Event, Result<(ExpandoObject CompliantEvent, JsonObject CompliantContent, ConstraintValidationContext ConstraintValidationContext), AppendResult> Result)> validated = [];
        Dictionary<EventSourceName, EventSourceDefinition?>? definitionsByName = null;
        foreach (var (eventToAppend, index) in events.Select((@event, index) => (@event, index)))
        {
            if (IsFencedByMerge(eventToAppend.EventSourceId))
            {
                validated.Add((eventToAppend, AppendResult.Failed(correlationId, [AppendError.EventSourceIsBeingMerged])));
                continue;
            }

            var resolvedEventSourceType = await ResolveBatchEventSource(eventToAppend);
            if (resolvedEventSourceType.TryGetError(out var eventSourceError))
            {
                validated.Add((eventToAppend, eventSourceError));
                continue;
            }

            var e = eventToAppend with { EventSourceType = resolvedEventSourceType.GetResult() };
            var result = await PrepareCompliantEvent(e.EventSourceType, e.EventSourceId, e.eventStreamType, e.eventStreamId, e.EventType, e.Content, correlationId, e.Subject, batchClaims, keyUses?[index]);
            validated.Add((e, result));
        }

        await ReadPersistedConstraintClaims(validated.Where(_ => _.Result.IsSuccess).Select(_ => _.Result.GetResult().ConstraintValidationContext).ToList(), batchClaims);

        for (var index = 0; index < validated.Count; index++)
        {
            var (e, prepared) = validated[index];
            if (!prepared.IsSuccess) continue;
            validated[index] = (e, await ValidateConstraints(prepared.GetResult(), e.EventSourceType, e.EventSourceId, e.eventStreamId, e.EventType, correlationId));
        }

        return validated;

        async Task<Result<EventSourceType, AppendResult>> ResolveBatchEventSource(EventToAppend eventToAppend)
        {
            var name = eventToAppend.EventSource;
            if (name?.IsSet != true)
            {
                return eventToAppend.EventSourceType;
            }

            definitionsByName ??= [];
            if (!definitionsByName.TryGetValue(name, out var definition))
            {
                definition = await EventSourcesStorage.Find(name);
                definitionsByName.Add(name, definition);
            }

            return EventSourceResolution.ResolveDefinition((name, eventToAppend.EventSourceType, eventToAppend.eventStreamType), definition, correlationId);
        }
    }
}
