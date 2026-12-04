// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Validation;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Sequences;
using Cratis.DependencyInjection;
using Owner = Cratis.Chronicle.Contracts.Events.EventTypeOwner;
using Registration = Cratis.Chronicle.Contracts.Events.EventTypeRegistration;

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// Keeps kernel event type identifiers and server ownership out of client registration commands.
/// </summary>
[Singleton]
public class KernelEventTypeRegistrationCommandFilter : ICommandFilter
{
    /// <inheritdoc/>
    public Task<CommandResult> OnExecution(CommandContext context)
    {
        var refusal = context.Command switch
        {
            RegisterSingleEventType command => CheckSingle(command),
            RegisterEventTypes command => CheckBatch(command),
            CreateEventType command => CheckName(command),
            _ => null
        };

        if (refusal is null)
        {
            return Task.FromResult<CommandResult>(null!);
        }

        var result = CommandResult.Success(context.CorrelationId);
        result.ValidationResults = [refusal];
        return Task.FromResult(result);
    }

    static ValidationResult? CheckSingle(RegisterSingleEventType command) =>
        command.Type is not null && !EventTypeIdCharacters.IsValid(command.Type.Type?.Id)
            ? ValidationResult.Error(EventTypeIdCharacters.Required, [nameof(command.Type)])
            : CheckOwnership(command.EventStore, command.Type, nameof(command.Type));

    static ValidationResult? CheckBatch(RegisterEventTypes command)
    {
        var index = 0;
        foreach (var registration in command.Types ?? [])
        {
            if (registration?.Type is { } type && !EventTypeIdCharacters.IsValid(type.Id))
            {
                return ValidationResult.Error(EventTypeIdCharacters.Required, [$"{nameof(command.Types)}[{index}].Type.Id"]);
            }

            var refusal = CheckOwnership(command.EventStore, registration, nameof(command.Types));
            if (refusal is not null)
            {
                return refusal;
            }

            index++;
        }

        return null;
    }

    static ValidationResult? CheckName(CreateEventType command)
    {
        if (!EventTypeIdCharacters.IsValid(command.Name?.Value))
        {
            return ValidationResult.Error(EventTypeIdCharacters.NameRequired, [nameof(command.Name)]);
        }

        return SystemSequenceAppendRules.IsServerOwned(command.EventStore, command.Name?.Value)
            ? ValidationResult.Error(SystemSequenceAppendRules.RegistrationRefusal, [nameof(command.Name)])
            : null;
    }

    static ValidationResult? CheckOwnership(EventStoreName store, Registration? registration, string member) =>
        registration?.Owner == Owner.Server || SystemSequenceAppendRules.IsServerOwned(store, registration?.Type?.Id)
            ? ValidationResult.Error(SystemSequenceAppendRules.RegistrationRefusal, [member])
            : null;
}
