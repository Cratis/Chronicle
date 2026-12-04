// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Validation;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Refuses server-owned types in client append commands targeting the system event sequence.
/// </summary>
/// <param name="storage">Storage for looking up registered ownership in the target event store.</param>
[Singleton]
public class SystemSequenceAppendCommandFilter(IStorage storage) : ICommandFilter
{
    readonly SystemStoreCommandFilter _routingValidation = new();

    /// <inheritdoc/>
    public async Task<CommandResult> OnExecution(CommandContext context)
    {
        var target = GetTarget(context.Command);
        if (target is null || target.Sequence != EventSequenceId.System)
        {
            return null!;
        }

        if (string.IsNullOrWhiteSpace(target.Store?.Value))
        {
            return null!;
        }

        // Ordinary filter ordering is unspecified. Validate routing before reading from the target store.
        var validation = await _routingValidation.OnExecution(context);
        if (validation?.IsSuccess == false)
        {
            return validation;
        }

        var ids = target.Types.OfType<EventType>().Where(_ => !string.IsNullOrWhiteSpace(_.Id)).Select(_ => new EventTypeId(_.Id));
        var refused = await SystemSequenceAppendRules.ServerOwnedTypes(storage.GetEventStore(target.Store).EventTypes, ids);
        if (refused.Count == 0)
        {
            return null!;
        }

        var result = CommandResult.Success(context.CorrelationId);
        result.ValidationResults = [ValidationResult.Error(SystemSequenceAppendRules.Refusal, [target.Member])];
        return result;
    }

    static AppendTarget? GetTarget(object command) => command switch
    {
        Append value => Single(value.EventStore, value.EventSequenceId, value.EventType),
        AppendWithNamedTags value => Single(value.EventStore, value.EventSequenceId, value.EventType),
        AppendOnce value => Single(value.EventStore, value.EventSequenceId, value.EventType),
        AppendOnceWithNamedTags value => Single(value.EventStore, value.EventSequenceId, value.EventType),
        Compensate value => Single(value.EventStore, value.EventSequenceId, value.EventType),
        _ => GetBatchTarget(command)
    };

    static AppendTarget? GetBatchTarget(object command) => command switch
    {
        AppendMany value => Batch(value.EventStore, value.EventSequenceId, value.Events, _ => _?.EventType),
        AppendManyWithNamedTags value => Batch(value.EventStore, value.EventSequenceId, value.Events, _ => _?.EventType),
        AppendManyForEventSources value => Batch(value.EventStore, value.EventSequenceId, value.Events, _ => _?.EventType),
        AppendManyForEventSourcesWithNamedTags value => Batch(value.EventStore, value.EventSequenceId, value.Events, _ => _?.EventType),
        _ => GetKeyedBatchTarget(command)
    };

    static AppendTarget? GetKeyedBatchTarget(object command) => command switch
    {
        AppendManyOnce value => Batch(value.EventStore, value.EventSequenceId, value.Events, _ => _?.Event?.EventType),
        AppendManyOnceWithNamedTags value => Batch(value.EventStore, value.EventSequenceId, value.Events, _ => _?.Event?.EventType),
        _ => null
    };

    static AppendTarget Single(EventStoreName store, EventSequenceId sequence, EventType? type) =>
        new(store, sequence, [type], nameof(Append.EventType));

    static AppendTarget Batch<T>(EventStoreName store, EventSequenceId sequence, IEnumerable<T>? events, Func<T, EventType?> type) =>
        new(store, sequence, (events ?? []).Select(type), nameof(AppendMany.Events));

    sealed record AppendTarget(EventStoreName Store, EventSequenceId Sequence, IEnumerable<EventType?> Types, string Member);
}
