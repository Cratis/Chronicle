// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;
using MongoDB.Bson;
using context = Cratis.Chronicle.Integration.for_ReadModels.when_a_read_model_keeps_times_of_day_as_text.and_the_choice_is_made_later.context;

namespace Cratis.Chronicle.Integration.for_ReadModels.when_a_read_model_keeps_times_of_day_as_text;

/// <summary>
/// A read model that already has documents is rebuilt from its events, which still hold the decimals the documents lost.
/// </summary>
/// <param name="context">The test context.</param>
[Collection(ChronicleCollection.Name)]
public class and_the_choice_is_made_later(context context) : Given<context>(context)
{
    static readonly TimeOnly _start = new(TimeOnly.MaxValue.Ticks);

    public class context(ChronicleFixture fixture) : Specification(fixture)
    {
        const string CollectionName = "RebuiltShifts";

        public EventSourceId ShiftId { get; } = "rebuilt-shift-1";
        public BsonType? StoredBefore { get; private set; }
        public BsonType? StoredAfter { get; private set; }
        public RebuiltShift? Before { get; private set; }
        public RebuiltShift? After { get; private set; }

        public bool StoreKeepsText => StoredReadModelDocument.CanBeInspected(ChronicleFixture);

        public override IEnumerable<Type> EventTypes => [typeof(ShiftPlanned)];

        public override IEnumerable<Type> ModelBoundProjections => [typeof(RebuiltShift)];

        async Task Because()
        {
            if (!StoreKeepsText)
            {
                return;
            }

            var projectionId = EventStore.Projections.GetProjectionIdForModel<RebuiltShift>();
            var handler = EventStore.Projections.GetAllHandlers().Single(_ => _.Id == projectionId);
            await handler.WaitTillSubscribed();
            var appended = await EventStore.EventLog.Append(ShiftId, new ShiftPlanned(_start));
            await handler.WaitTillReachesEventSequenceNumber(appended.SequenceNumber);
            StoredBefore = await ReadStoredType();
            Before = await EventStore.ReadModels.GetInstanceById<RebuiltShift>(ShiftId.Value);

            await ChooseText();

            // Registering starts the replay; nothing here asks for one.
            StoredAfter = await ReadinessWait.Until(ReadStoredType, type => type == BsonType.String);
            After = await EventStore.ReadModels.GetInstanceById<RebuiltShift>(ShiftId.Value);
        }

        // Sends what the client sends once the attribute is added to the type.
        async Task ChooseText()
        {
            var readModels = ((IChronicleServicesAccessor)EventStore.Connection).Services.ReadModels;
            var identifier = typeof(RebuiltShift).GetReadModelIdentifier().Value;
            var definitions = await readModels.GetDefinitions(new() { EventStore = EventStore.Name });
            var definition = definitions.ReadModels.Single(_ => _.Type.Identifier == identifier);
            definition.TimesOfDay = TimeOfDayFormat.Text;
            await readModels.RegisterMany(new()
            {
                EventStore = EventStore.Name,
                Owner = ReadModelOwner.Client,
                ReadModels = [definition]
            });
        }

        async Task<BsonType?> ReadStoredType() =>
            StoredReadModelDocument.Field(await StoredReadModelDocument.Read(ChronicleFixture, CollectionName), nameof(RebuiltShift.Start))?.BsonType;
    }

    [Fact] void should_store_a_date_before() => (!Context.StoreKeepsText || Context.StoredBefore == BsonType.DateTime).ShouldBeTrue();
    [Fact] void should_have_lost_decimals_before() => (!Context.StoreKeepsText || Context.Before?.Start == new TimeOnly(23, 59, 59, 999)).ShouldBeTrue();
    [Fact] void should_store_text_after() => (!Context.StoreKeepsText || Context.StoredAfter == BsonType.String).ShouldBeTrue();
    [Fact] void should_give_back_every_decimal_after() => (!Context.StoreKeepsText || Context.After?.Start == _start).ShouldBeTrue();
}

[FromEvent<ShiftPlanned>]
public record RebuiltShift(string Id, TimeOnly Start);
