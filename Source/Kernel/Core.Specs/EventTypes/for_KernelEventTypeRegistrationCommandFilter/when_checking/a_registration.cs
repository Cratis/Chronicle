// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Events.EventSequences;
using Cratis.Chronicle.Security;
using Owner = Cratis.Chronicle.Contracts.Events.EventTypeOwner;
using Registration = Cratis.Chronicle.Contracts.Events.EventTypeRegistration;

namespace Cratis.Chronicle.EventTypes.for_KernelEventTypeRegistrationCommandFilter.when_checking;

public class a_registration : Specification
{
    readonly KernelEventTypeRegistrationCommandFilter _filter = new();

    [Theory]
    [InlineData("store", nameof(EventRevised), true)]
    [InlineData("store", "eventrevised", true)]
    [InlineData("store", "EventRevised ", true)]
    [InlineData("store", "ＥｖｅｎｔＲｅｖｉｓｅｄ", true)]
    [InlineData("store", nameof(EventStoreAdded), true)]
    [InlineData("store", nameof(UserRemoved), false)]
    [InlineData("store", "client-event", false)]
    [InlineData("System", nameof(UserRemoved), true)]
    [InlineData("System", nameof(EventRevised), true)]
    public async Task should_reserve_event_type_ids_for_the_target_store(string store, string id, bool refused)
    {
        var registration = new Registration { Type = new() { Id = id }, Owner = Owner.Client };
        await ShouldRefuse(new RegisterSingleEventType(store, registration), refused);
        await ShouldRefuse(new RegisterEventTypes(store, [registration], false), refused);
        await ShouldRefuse(new CreateEventType(store, id), refused);
    }

    [Theory]
    [InlineData("store")]
    [InlineData("System")]
    public async Task should_refuse_a_client_request_for_server_ownership(string store)
    {
        var registration = new Registration { Type = new() { Id = "client-event" }, Owner = Owner.Server };
        await ShouldRefuse(new RegisterSingleEventType(store, registration), true);
        await ShouldRefuse(new RegisterEventTypes(store, [registration], false), true);
    }

    [Theory]
    [InlineData("EventRevised\u00AD")]
    [InlineData("EventRevised\u200B")]
    [InlineData("EventRevised\uFE0F")]
    [InlineData("Event\u0007Revised")]
    [InlineData("client-event\u0000")]
    public async Task should_refuse_invisible_characters_with_the_invalid_identifier_error(string id)
    {
        var registration = new Registration { Type = new() { Id = id }, Owner = Owner.Client };
        await ShouldRefuseAsInvalid(new RegisterSingleEventType("store", registration));
        await ShouldRefuseAsInvalid(new RegisterEventTypes("store", [registration], false));
        await ShouldRefuseAsInvalid(new CreateEventType("store", id), "Event type name is required.");
    }

    [Fact]
    public async Task should_accept_an_ordinary_space_inside_an_identifier()
    {
        var registration = new Registration { Type = new() { Id = "client event" }, Owner = Owner.Client };
        await ShouldRefuse(new RegisterSingleEventType("store", registration), false);
        await ShouldRefuse(new RegisterEventTypes("store", [registration], false), false);
        await ShouldRefuse(new CreateEventType("store", "client event"), false);
    }

    async Task ShouldRefuseAsInvalid(object command, string message = "Event type identifier is required.")
    {
        var context = new CommandContext(CorrelationId.New(), command.GetType(), command, [], new CommandContextValues());
        var result = await _filter.OnExecution(context);
        result.IsValid.ShouldBeFalse();
        result.ValidationResults.Single().Message.ShouldEqual(message);
    }

    async Task ShouldRefuse(object command, bool refused)
    {
        var context = new CommandContext(CorrelationId.New(), command.GetType(), command, [], new CommandContextValues());
        var result = await _filter.OnExecution(context);
        (result?.IsValid == false).ShouldEqual(refused);
    }
}
