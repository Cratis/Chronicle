// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    /// <inheritdoc/>
    public async Task<IdempotentAppendManyResult> AppendManyWithIdempotencyKeys(IEnumerable<EventToAppend> events, IReadOnlyList<IdempotencyKey?> idempotencyKeys, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy, ConcurrencyScopes concurrencyScopes)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        var materialized = events.ToList();
        if (materialized.Count != idempotencyKeys.Count)
        {
            return new(new AppendManyResult { CorrelationId = correlationId, Errors = [new("The idempotency key count must match the event count. Nothing was written.")] });
        }
        var repeated = idempotencyKeys.Where(key => key is not null).GroupBy(key => key!.Value, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1);
        if (repeated is not null)
        {
            return new(new AppendManyResult { CorrelationId = correlationId, Errors = [IdempotencyRefusals.Repeated(repeated.First()!)] });
        }
        var requests = materialized.Select((@event, index) => new KeyedAppend(@event, idempotencyKeys[index])).ToList();
        if (requests.Count > 0) await AppendKeyedBatch(requests, correlationId, causation, causedBy, concurrencyScopes);
        return MergeKeyedResults(requests, correlationId);
    }

    static ConcurrencyScopes RemainingScopes(IReadOnlyCollection<KeyedAppend> pending, ConcurrencyScopes submitted, IReadOnlyCollection<KeyedAppend>? batch) =>
        RemainingScopes(batch ?? pending, submitted);

    static ConcurrencyScopes RemainingScopes(IReadOnlyCollection<KeyedAppend> batch, ConcurrencyScopes submitted)
    {
        var remaining = batch.Where(request => request.Result is null).Select(request => request.Event.EventSourceId).Distinct()
            .ToDictionary(source => source, submitted.GetFor);

        // Guards still protect the remainder while anything remains to be written; a fully applied replay checks nothing.
        if (remaining.Count == 0 || submitted.Scopes.Count == 0) return new(remaining);

        var requestsBySource = batch.ToLookup(request => request.Event.EventSourceId);
        foreach (var (source, scope) in submitted.Scopes)
        {
            if (remaining.ContainsKey(source)) continue;
            if (!requestsBySource.Contains(source))
            {
                remaining.Add(source, scope);
            }
            else if (scope.ShouldBeValidated)
            {
                remaining.Add(source, FromHighestDurable(scope, requestsBySource[source]));
            }
        }

        return new(remaining);
    }

    static ConcurrencyScope FromHighestDurable(ConcurrencyScope scope, IEnumerable<KeyedAppend> settledRequests)
    {
        var highest = (EventSequenceNumber)settledRequests.Max(request => request.Result!.Result.SequenceNumber.Value);

        // The batch's own durable events moved the tail, so check from that point onward.
        // This cannot detect a concurrent write between the read and the batch's own durable event.
        return scope.SequenceNumber.IsActualValue && scope.SequenceNumber >= highest
            ? scope
            : scope with { SequenceNumber = highest };
    }

    static IdempotentAppendManyResult MergeKeyedResults(List<KeyedAppend> requests, CorrelationId correlationId)
    {
        var results = requests.Select(request => request.Result!).ToArray();
        var succeeded = results.All(result => result.IsSuccess);
        return new(new AppendManyResult
        {
            CorrelationId = correlationId,
            SequenceNumbers = succeeded ? results.Select(result => result.Result.SequenceNumber).ToArray() : [],
            Errors = results.SelectMany(result => result.Result.Errors).Distinct().ToArray(),
            ConstraintViolations = results.SelectMany(result => result.Result.ConstraintViolations).Distinct().ToArray(),
            ConcurrencyViolations = requests.SelectMany(request => request.ConcurrencyViolations).Distinct().ToArray(),
            ConcurrencyCheckPerformed = results.Any(result => result.Result.ConcurrencyCheckPerformed)
        })
        {
            Outcomes = succeeded ? results.Select(result => result.Outcome).ToArray() : [],
            Conflicts = results.SelectMany(result => result.Conflicts).Distinct().ToArray()
        };
    }
}
