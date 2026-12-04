// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Validation;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Refuses client appends of kernel event types to the system sequence.
/// </summary>
[Singleton]
public class SystemSequenceAppendCommandFilter : ICommandFilter
{
    static readonly IReadOnlyDictionary<Type, Func<object, AppendTarget>> _targets = new Dictionary<Type, Func<object, AppendTarget>>
    {
        [typeof(Append)] = Bind<Append>(command => Single(command.EventSequenceId, command.EventType)),
        [typeof(AppendWithNamedTags)] = Bind<AppendWithNamedTags>(command => Single(command.EventSequenceId, command.EventType)),
        [typeof(AppendOnce)] = Bind<AppendOnce>(command => Single(command.EventSequenceId, command.EventType)),
        [typeof(AppendOnceWithNamedTags)] = Bind<AppendOnceWithNamedTags>(command => Single(command.EventSequenceId, command.EventType)),
        [typeof(Compensate)] = Bind<Compensate>(command => Single(command.EventSequenceId, command.EventType)),
        [typeof(AppendMany)] = Bind<AppendMany>(command => Batch(command.EventSequenceId, command.Events, e => e?.EventType)),
        [typeof(AppendManyWithNamedTags)] = Bind<AppendManyWithNamedTags>(command => Batch(command.EventSequenceId, command.Events, e => e?.EventType)),
        [typeof(AppendManyForEventSources)] = Bind<AppendManyForEventSources>(command => Batch(command.EventSequenceId, command.Events, e => e?.EventType)),
        [typeof(AppendManyForEventSourcesWithNamedTags)] = Bind<AppendManyForEventSourcesWithNamedTags>(command => Batch(command.EventSequenceId, command.Events, e => e?.EventType)),
        [typeof(AppendManyOnce)] = Bind<AppendManyOnce>(command => Batch(command.EventSequenceId, command.Events, e => e?.Event?.EventType)),
        [typeof(AppendManyOnceWithNamedTags)] = Bind<AppendManyOnceWithNamedTags>(command => Batch(command.EventSequenceId, command.Events, e => e?.Event?.EventType))
    };

    /// <inheritdoc/>
    public Task<CommandResult> OnExecution(CommandContext context)
    {
        if (!_targets.TryGetValue(context.Type, out var extract))
        {
            return Task.FromResult<CommandResult>(null!);
        }

        var target = extract(context.Command);
        if (!SystemSequenceAppendRules.IsSystem(target.Sequence) || !target.Types.Any(type => SystemSequenceAppendRules.IsServerOwned(type?.Id)))
        {
            return Task.FromResult<CommandResult>(null!);
        }

        var result = CommandResult.Success(context.CorrelationId);
        result.ValidationResults = [ValidationResult.Error(SystemSequenceAppendRules.Refusal, [target.Member])];
        return Task.FromResult(result);
    }

    static Func<object, AppendTarget> Bind<T>(Func<T, AppendTarget> extract) => command => extract((T)command);

    static AppendTarget Single(EventSequenceId sequence, EventType? type) =>
        new(sequence, [type], nameof(Append.EventType));

    static AppendTarget Batch<T>(EventSequenceId sequence, IEnumerable<T>? events, Func<T, EventType?> type) =>
        new(sequence, (events ?? []).Select(type), nameof(AppendMany.Events));

    sealed record AppendTarget(EventSequenceId Sequence, IEnumerable<EventType?> Types, string Member);
}
