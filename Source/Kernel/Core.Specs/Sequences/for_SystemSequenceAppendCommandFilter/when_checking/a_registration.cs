// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Events.EventSequences;
using Registration = Cratis.Chronicle.Contracts.Events.EventTypeRegistration;
using Owner = Cratis.Chronicle.Contracts.Events.EventTypeOwner;

namespace Cratis.Chronicle.Sequences.for_SystemSequenceAppendCommandFilter.when_checking;

public class a_registration : Specification
{
    readonly KernelEventTypeRegistrationCommandFilter _filter = new();

    [Theory]
    [InlineData(true, true, Owner.Client)]
    [InlineData(false, true, Owner.Client)]
    [InlineData(true, false, Owner.Server)]
    [InlineData(false, false, Owner.Server)]
    [InlineData(true, false, Owner.Client)]
    [InlineData(false, false, Owner.Client)]
    public async Task should_reserve_kernel_ids_and_server_ownership(bool single, bool kernelId, Owner owner)
    {
        var registration = new Registration { Type = new() { Id = kernelId ? nameof(EventRevised) : "client-event" }, Owner = owner };
        object command = single ? new RegisterSingleEventType("store", registration) : new RegisterEventTypes("store", [registration], false);
        var result = await Execute(command);

        (result?.IsValid == false).ShouldEqual(kernelId || owner == Owner.Server);
    }

    [Theory]
    [InlineData(nameof(EventRevised), true)]
    [InlineData("client-event", false)]
    public async Task should_reserve_kernel_ids_when_creating_a_type(string id, bool refused)
    {
        var result = await Execute(new CreateEventType("store", id));
        (result?.IsValid == false).ShouldEqual(refused);
    }

    Task<CommandResult> Execute(object command) => _filter.OnExecution(new(CorrelationId.New(), command.GetType(), command, [], new CommandContextValues()));
}
