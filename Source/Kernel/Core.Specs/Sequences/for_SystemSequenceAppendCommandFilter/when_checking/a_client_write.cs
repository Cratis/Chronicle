// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.EventSequences;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Sequences.for_SystemSequenceAppendCommandFilter.when_checking;

public class a_client_write : Specification
{
    static readonly EventType _server = new(typeof(EventRevised).GetEventType().Id.Value, 2, false);
    static readonly EventType _client = new("client-event", 1, false);

    readonly SystemSequenceAppendCommandFilter _filter = new();

    public enum WriteForm
    {
        Append = 0,
        AppendWithNamedTags = 1,
        AppendOnce = 2,
        AppendOnceWithNamedTags = 3,
        AppendMany = 4,
        AppendManyWithNamedTags = 5,
        AppendManyForEventSources = 6,
        AppendManyForEventSourcesWithNamedTags = 7,
        AppendManyOnce = 8,
        AppendManyOnceWithNamedTags = 9,
        Compensate = 10,
        UnitOfWork = 11
    }

    public static TheoryData<WriteForm> AppendForms() => [.. Enum.GetValues<WriteForm>()];

    [Theory]
    [MemberData(nameof(AppendForms))]
    public async Task should_refuse_server_owned_events_to_system(WriteForm form)
    {
        var command = Command(form, EventSequenceId.System, _server);
        var result = await _filter.OnExecution(ContextFor(command));
        result.IsValid.ShouldBeFalse();
        result.ValidationResults.Count().ShouldEqual(1);
    }

    [Theory]
    [MemberData(nameof(AppendForms))]
    public async Task should_leave_client_owned_events_to_system_on_the_normal_path(WriteForm form) =>
        (await _filter.OnExecution(ContextFor(Command(form, EventSequenceId.System, _client)))).ShouldBeNull();

    [Theory]
    [MemberData(nameof(AppendForms))]
    public async Task should_leave_server_owned_events_to_the_log_on_the_normal_path(WriteForm form) =>
        (await _filter.OnExecution(ContextFor(Command(form, EventSequenceId.Log, _server)))).ShouldBeNull();

    [Theory]
    [InlineData("System")]
    [InlineData(" system")]
    [InlineData("system ")]
    [InlineData("Ｓｙｓｔｅｍ")]
    public async Task should_recognize_equivalent_system_destinations(string destination)
    {
        var command = Command(WriteForm.Append, destination, _server);
        (await _filter.OnExecution(ContextFor(command))).IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData("store", nameof(EventRevised), true)]
    [InlineData("store", "eventrevised", true)]
    [InlineData("store", "EventRevised ", true)]
    [InlineData("store", "ＥｖｅｎｔＲｅｖｉｓｅｄ", true)]
    [InlineData("store", nameof(EventStoreAdded), true)]
    [InlineData("store", nameof(UserRemoved), false)]
    [InlineData("System", nameof(UserRemoved), true)]
    [InlineData("System", nameof(EventRevised), true)]
    public async Task should_reserve_event_type_ids_for_the_target_store(string store, string id, bool refused)
    {
        var command = new Append(store, "Default", EventSequenceId.System, "source", "Default", "All", "Default", new(id, 1, false), "{}");
        var result = await _filter.OnExecution(ContextFor(command));
        (result?.IsValid == false).ShouldEqual(refused);
    }

    [Theory]
    [InlineData("EventRevised\u00AD")]
    [InlineData("EventRevised\u200B")]
    [InlineData("EventRevised\uFE0F")]
    [InlineData("client-event\u0007")]
    public async Task should_refuse_invisible_characters_in_any_sequence_with_the_invalid_identifier_error(string id)
    {
        var command = new Append("store", "Default", EventSequenceId.Log, "source", "Default", "All", "Default", new(id, 1, false), "{}");
        var result = await _filter.OnExecution(ContextFor(command));
        result.IsValid.ShouldBeFalse();
        result.ValidationResults.Single().Message.ShouldEqual("Event type identifier is required.");
    }

    [Theory]
    [InlineData("System\u00AD")]
    [InlineData("System\u200B")]
    [InlineData("Sys\u00A0tem")]
    [InlineData("event\u0007-log")]
    public async Task should_refuse_destination_sequences_with_invisible_characters_with_the_invalid_identifier_error(string destination)
    {
        var result = await _filter.OnExecution(ContextFor(Command(WriteForm.Append, destination, _client)));
        result.IsValid.ShouldBeFalse();
        result.ValidationResults.Single().Message.ShouldEqual("Event sequence identifier is required.");
    }

    [Theory]
    [InlineData("event-log")]
    [InlineData("my event log")]
    public async Task should_accept_ordinary_destination_sequences(string destination) =>
        (await _filter.OnExecution(ContextFor(Command(WriteForm.Append, destination, _client)))).ShouldBeNull();

    [Fact]
    public async Task should_accept_an_ordinary_space_inside_an_event_type_id()
    {
        var type = new EventType("client event", 1, false);
        (await _filter.OnExecution(ContextFor(Command(WriteForm.Append, EventSequenceId.Log, type)))).ShouldBeNull();
    }

    static CommandContext ContextFor(object command) => new(CorrelationId.New(), command.GetType(), command, [], new CommandContextValues());

    static object Command(WriteForm form, EventSequenceId sequence, EventType type) => form switch
    {
        WriteForm.Append => new Append("store", "Default", sequence, "source", "Default", "All", "Default", type, "{}"),
        WriteForm.AppendWithNamedTags => new AppendWithNamedTags("store", "Default", sequence, "source", "Default", "All", "Default", type, "{}", []),
        WriteForm.AppendOnce => new AppendOnce("store", "Default", sequence, "source", "Default", "All", "Default", type, "{}", "key"),
        WriteForm.AppendOnceWithNamedTags => new AppendOnceWithNamedTags("store", "Default", sequence, "source", "Default", "All", "Default", type, "{}", "key", []),
        WriteForm.Compensate => new Compensate("store", "Default", sequence, 0, type, "{}"),
        _ => BatchCommand(form, sequence, type)
    };

    static object BatchCommand(WriteForm form, EventSequenceId sequence, EventType type) => form switch
    {
        WriteForm.AppendMany => new AppendMany("store", "Default", sequence, "source", [new(_client, "{}"), new(type, "{}")]),
        WriteForm.AppendManyWithNamedTags => new AppendManyWithNamedTags("store", "Default", sequence, "source", [new(_client, "{}", []), new(type, "{}", [])]),
        _ => MultiSourceCommand(form, sequence, type)
    };

    static object MultiSourceCommand(WriteForm form, EventSequenceId sequence, EventType type) => form switch
    {
        WriteForm.AppendManyForEventSources => new AppendManyForEventSources("store", "Default", sequence, [ForSource(_client), ForSource(type)]),
        WriteForm.AppendManyForEventSourcesWithNamedTags => new AppendManyForEventSourcesWithNamedTags("store", "Default", sequence, [ForSourceWithNamedTags(_client), ForSourceWithNamedTags(type)]),
        WriteForm.AppendManyOnce => new AppendManyOnce("store", "Default", sequence, [new(ForSource(type), "key")]),
        WriteForm.AppendManyOnceWithNamedTags => new AppendManyOnceWithNamedTags("store", "Default", sequence, [new(ForSourceWithNamedTags(type), "key")]),
        WriteForm.UnitOfWork => new AppendManyForEventSources("store", "Default", sequence, [ForSource(_client), ForSource(type)], ConcurrencyScopes: [new("source", new(0, true))]),
        _ => throw new ArgumentOutOfRangeException(nameof(form))
    };

    static EventForEventSourceId ForSource(EventType type) => new("source", "Default", "All", "Default", type, "{}");

    static EventForEventSourceIdWithNamedTags ForSourceWithNamedTags(EventType type) => new("source", "Default", "All", "Default", type, "{}", [], []);
}
