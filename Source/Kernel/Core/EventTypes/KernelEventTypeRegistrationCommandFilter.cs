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
    public Task<CommandResult> OnExecution(CommandContext context) => context.Command switch
    {
        RegisterSingleEventType command => Verdict(context, Refuses(command.EventStore, command.Type), nameof(command.Type)),
        RegisterEventTypes command => Verdict(context, command.Types?.Any(type => Refuses(command.EventStore, type)) == true, nameof(command.Types)),
        CreateEventType command => Verdict(context, SystemSequenceAppendRules.IsServerOwned(command.EventStore, command.Name?.Value), nameof(command.Name)),
        _ => Task.FromResult<CommandResult>(null!)
    };

    static bool Refuses(EventStoreName store, Registration? registration) =>
        registration?.Owner == Owner.Server || SystemSequenceAppendRules.IsServerOwned(store, registration?.Type?.Id);

    static Task<CommandResult> Verdict(CommandContext context, bool refused, string member)
    {
        if (!refused)
        {
            return Task.FromResult<CommandResult>(null!);
        }

        var result = CommandResult.Success(context.CorrelationId);
        result.ValidationResults = [ValidationResult.Error(SystemSequenceAppendRules.RegistrationRefusal, [member])];
        return Task.FromResult(result);
    }
}
