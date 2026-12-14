// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Validation;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Refuses client appends of kernel event types to the system sequence.
/// </summary>
[Singleton]
public class SystemSequenceAppendCommandFilter : ICommandFilter
{
    static readonly Dictionary<Type, Func<object, AppendTarget>> _targets = new()
    {
        [typeof(Append)] = Bind<Append>(command => Single(command.EventStore, command.EventSequenceId, command.EventType)),
        [typeof(AppendWithNamedTags)] = Bind<AppendWithNamedTags>(command => Single(command.EventStore, command.EventSequenceId, command.EventType)),
        [typeof(AppendOnce)] = Bind<AppendOnce>(command => Single(command.EventStore, command.EventSequenceId, command.EventType)),
        [typeof(AppendOnceWithNamedTags)] = Bind<AppendOnceWithNamedTags>(command => Single(command.EventStore, command.EventSequenceId, command.EventType)),
        [typeof(ScheduleAppend)] = Bind<ScheduleAppend>(command => Single(command.EventStore, command.EventSequenceId, command.EventType)),
        [typeof(Compensate)] = Bind<Compensate>(command => Single(command.EventStore, command.EventSequenceId, command.EventType)),
        [typeof(AppendMany)] = Bind<AppendMany>(command => Batch(command.EventStore, command.EventSequenceId, command.Events, e => e?.EventType)),
        [typeof(AppendManyWithNamedTags)] = Bind<AppendManyWithNamedTags>(command => Batch(command.EventStore, command.EventSequenceId, command.Events, e => e?.EventType)),
        [typeof(AppendManyForEventSources)] = Bind<AppendManyForEventSources>(command => Batch(command.EventStore, command.EventSequenceId, command.Events, e => e?.EventType)),
        [typeof(AppendManyForEventSourcesWithNamedTags)] = Bind<AppendManyForEventSourcesWithNamedTags>(command => Batch(command.EventStore, command.EventSequenceId, command.Events, e => e?.EventType)),
        [typeof(AppendManyOnce)] = Bind<AppendManyOnce>(command => Batch(command.EventStore, command.EventSequenceId, command.Events, e => e?.Event?.EventType, "Event.EventType.Id")),
        [typeof(AppendManyOnceWithNamedTags)] = Bind<AppendManyOnceWithNamedTags>(command => Batch(command.EventStore, command.EventSequenceId, command.Events, e => e?.Event?.EventType, "Event.EventType.Id"))
    };

    /// <inheritdoc/>
    public Task<CommandResult> OnExecution(CommandContext context)
    {
        if (!_targets.TryGetValue(context.Type, out var extract))
        {
            return Task.FromResult<CommandResult>(null!);
        }

        var target = extract(context.Command);
        var refusal = FindRefusal(target);
        if (refusal is null)
        {
            return Task.FromResult<CommandResult>(null!);
        }

        var result = CommandResult.Success(context.CorrelationId);
        result.ValidationResults = [refusal];
        return Task.FromResult(result);
    }

    static ValidationResult? FindRefusal(AppendTarget target)
    {
        if (!EventTypeIdCharacters.IsValid(target.Sequence?.Value))
        {
            return ValidationResult.Error(EventTypeIdCharacters.SequenceRequired, [nameof(Append.EventSequenceId)]);
        }

        var systemSequence = SystemSequenceAppendRules.IsSystem(target.Sequence);
        var protectedType = false;
        var index = 0;
        foreach (var type in target.Types)
        {
            if (type is not null && !EventTypeIdCharacters.IsValid(type.Id))
            {
                var member = target.IdentifierPath is null ? target.Member : $"{target.Member}[{index}].{target.IdentifierPath}";
                return ValidationResult.Error(EventTypeIdCharacters.Required, [member]);
            }

            protectedType |= systemSequence && SystemSequenceAppendRules.IsServerOwned(target.Store, type?.Id);
            index++;
        }

        return protectedType ? ValidationResult.Error(SystemSequenceAppendRules.Refusal, [target.Member]) : null;
    }

    static Func<object, AppendTarget> Bind<T>(Func<T, AppendTarget> extract) => command => extract((T)command);

    static AppendTarget Single(EventStoreName store, EventSequenceId sequence, EventType? type) =>
        new(store, sequence, [type], nameof(Append.EventType), null);

    static AppendTarget Batch<T>(EventStoreName store, EventSequenceId sequence, IEnumerable<T>? events, Func<T, EventType?> type, string identifierPath = "EventType.Id") =>
        new(store, sequence, (events ?? []).Select(type), nameof(AppendMany.Events), identifierPath);

    sealed record AppendTarget(EventStoreName Store, EventSequenceId Sequence, IEnumerable<EventType?> Types, string Member, string? IdentifierPath);
}
