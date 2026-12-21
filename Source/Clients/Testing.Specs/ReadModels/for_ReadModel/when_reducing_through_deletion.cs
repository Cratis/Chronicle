// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModel;

public class when_reducing_through_deletion : Specification
{
    Balance? _deleted;
    Balance? _recreated;

    async Task Because()
    {
        var initial = new Balance("previous");
        _deleted = await ReadModel.Reduce<Balance, Balance>(initial, new ClearBalance());
        _recreated = await ReadModel.Reduce<Balance, Balance>(initial, new ClearBalance(), new AddCredit("a"), new AddCredit("b"));
    }

    [Fact] void should_return_null_when_the_last_event_deletes_the_model() => _deleted.ShouldBeNull();
    [Fact] void should_start_again_from_null_and_pass_events_in_sequence_order() => _recreated.ShouldEqual(new Balance("1:a;2:b;"));

    [EventType]
    public record AddCredit(string Name);

    [EventType]
    public record ClearBalance;

    public record Balance(string History)
    {
        public static Balance? Reduce(ClearBalance @event, Balance? current, EventContext context) => null;

        public static Balance Reduce(AddCredit @event, Balance? current, EventContext context) =>
            new($"{current?.History}{context.SequenceNumber.Value}:{@event.Name};");
    }
}
