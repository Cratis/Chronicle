// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;
using context = Cratis.Chronicle.Integration.for_ReadModels.when_a_read_model_keeps_times_of_day_as_text.and_it_is_joined_on_a_time.context;

namespace Cratis.Chronicle.Integration.for_ReadModels.when_a_read_model_keeps_times_of_day_as_text;

[Collection(ChronicleCollection.Name)]
public class and_it_is_joined_on_a_time(context context) : Given<context>(context)
{
    const string HandoverName = "Night handover";

    public class context(ChronicleFixture fixture) : Specification(fixture)
    {
        static readonly EventSourceId _matching = "joined-shift-1";
        static readonly EventSourceId _oneTickEarlier = "joined-shift-2";

        public ShiftWithHandover? Matching { get; private set; }
        public ShiftWithHandover? OneTickEarlier { get; private set; }

        public bool StoreKeepsText => StoredReadModelDocument.CanBeInspected(ChronicleFixture);

        public override IEnumerable<Type> EventTypes => [typeof(ShiftPlanned), typeof(HandoverNamed)];

        // The SQL sinks refuse the read model, and a refused read model stops the registration of all of them.
        public override IEnumerable<Type> ModelBoundProjections => StoreKeepsText ? [typeof(ShiftWithHandover)] : [];

        async Task Because()
        {
            if (!StoreKeepsText)
            {
                return;
            }

            var projectionId = EventStore.Projections.GetProjectionIdForModel<ShiftWithHandover>();
            var handler = EventStore.Projections.GetAllHandlers().Single(_ => _.Id == projectionId);
            await handler.WaitTillSubscribed();
            await EventStore.EventLog.Append(_matching, new ShiftPlanned(new(TimeOnly.MaxValue.Ticks)));
            await EventStore.EventLog.Append(_oneTickEarlier, new ShiftPlanned(new(TimeOnly.MaxValue.Ticks - 1)));
            var named = await EventStore.EventLog.Append("23:59:59.9999999", new HandoverNamed(HandoverName));
            await handler.WaitTillReachesEventSequenceNumber(named.SequenceNumber);

            Matching = await EventStore.ReadModels.GetInstanceById<ShiftWithHandover>(_matching.Value);
            OneTickEarlier = await EventStore.ReadModels.GetInstanceById<ShiftWithHandover>(_oneTickEarlier.Value);
        }
    }

    [Fact] void should_have_read_both_when_the_store_keeps_text() => (!Context.StoreKeepsText || (Context.Matching is not null && Context.OneTickEarlier is not null)).ShouldBeTrue();
    [Fact] void should_join_the_one_with_the_same_time() => (!Context.StoreKeepsText || Context.Matching?.Handover == HandoverName).ShouldBeTrue();
    [Fact] void should_not_join_the_one_a_tick_earlier() => (Context.OneTickEarlier?.Handover == HandoverName).ShouldBeFalse();
}

[EventType]
public record HandoverNamed(string Name);

[TimesOfDayAsText]
[FromEvent<ShiftPlanned>]
public record ShiftWithHandover(
    string Id,
    TimeOnly Start,
    [Join<HandoverNamed>(on: nameof(Start), eventPropertyName: nameof(HandoverNamed.Name))] string? Handover);
