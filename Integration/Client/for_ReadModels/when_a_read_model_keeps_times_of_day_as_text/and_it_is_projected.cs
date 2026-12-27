// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.Integration.for_ReadModels.when_a_read_model_keeps_times_of_day_as_text.and_it_is_projected.context;

namespace Cratis.Chronicle.Integration.for_ReadModels.when_a_read_model_keeps_times_of_day_as_text;

[Collection(ChronicleCollection.Name)]
public class and_it_is_projected(context context) : Given<context>(context)
{
    static readonly TimeOnly _start = new(TimeOnly.MaxValue.Ticks);

    public class context(ChronicleFixture fixture) : Specification(fixture)
    {
        const string CollectionName = "PlannedShifts";

        public EventSourceId ShiftId { get; } = "planned-shift-1";
        public PlannedShift? ByKey { get; private set; }
        public IEnumerable<PlannedShift> All { get; private set; } = [];
        public PlannedShift? AfterReplay { get; private set; }
        public BsonValue? Stored { get; private set; }
        public BsonValue? StoredAfterReplay { get; private set; }
        public BsonDocument? Options { get; private set; }
        public BsonDocument? OptionsAfterReplay { get; private set; }

        public bool StoreKeepsText => StoredReadModelDocument.CanBeInspected(ChronicleFixture);

        public override IEnumerable<Type> EventTypes => [typeof(ShiftPlanned)];

        // The SQL sinks refuse the read model, and a refused read model stops the registration of all of them.
        public override IEnumerable<Type> ModelBoundProjections => StoreKeepsText ? [typeof(PlannedShift)] : [];

        async Task Because()
        {
            if (!StoreKeepsText)
            {
                return;
            }

            var projectionId = EventStore.Projections.GetProjectionIdForModel<PlannedShift>();
            var handler = EventStore.Projections.GetAllHandlers().Single(_ => _.Id == projectionId);
            await handler.WaitTillSubscribed();
            var appended = await EventStore.EventLog.Append(ShiftId, new ShiftPlanned(_start));
            await handler.WaitTillReachesEventSequenceNumber(appended.SequenceNumber);

            ByKey = await EventStore.ReadModels.GetInstanceById<PlannedShift>(ShiftId.Value);
            All = await EventStore.ReadModels.GetInstances<PlannedShift>();
            Stored = await ReadStoredStart();
            Options = await ReadCollectionOptions();

            await EventStore.WaitTillReplayed(await EventStore.Projections.Replay(projectionId));
            await handler.WaitTillReachesEventSequenceNumber(appended.SequenceNumber);

            AfterReplay = await EventStore.ReadModels.GetInstanceById<PlannedShift>(ShiftId.Value);
            StoredAfterReplay = await ReadStoredStart();
            OptionsAfterReplay = await ReadCollectionOptions();
        }

        async Task<BsonValue?> ReadStoredStart() =>
            StoredReadModelDocument.Field(await StoredReadModelDocument.Read(ChronicleFixture, CollectionName), nameof(PlannedShift.Start));

        async Task<BsonDocument?> ReadCollectionOptions()
        {
            using var collections = await ChronicleFixture.ReadModels.Database.ListCollectionsAsync(
                new ListCollectionsOptions { Filter = Builders<BsonDocument>.Filter.Eq("name", CollectionName) });
            return (await collections.FirstOrDefaultAsync())?["options"].AsBsonDocument;
        }
    }

    [Fact] void should_give_back_every_decimal_by_key() => (!Context.StoreKeepsText || Context.ByKey?.Start == _start).ShouldBeTrue();
    [Fact] void should_give_back_every_decimal_in_a_list() => (!Context.StoreKeepsText || Context.All.Select(_ => _.Start).SequenceEqual([_start])).ShouldBeTrue();
    [Fact] void should_give_back_every_decimal_after_a_replay() => (!Context.StoreKeepsText || Context.AfterReplay?.Start == _start).ShouldBeTrue();
    [Fact] void should_store_text() => (!Context.StoreKeepsText || IsText(Context.Stored)).ShouldBeTrue();
    [Fact] void should_store_text_after_a_replay() => (!Context.StoreKeepsText || IsText(Context.StoredAfterReplay)).ShouldBeTrue();
    [Fact] void should_guard_the_collection() => (!Context.StoreKeepsText || HasValidator(Context.Options)).ShouldBeTrue();
    [Fact] void should_guard_the_collection_after_a_replay() => (!Context.StoreKeepsText || HasValidator(Context.OptionsAfterReplay)).ShouldBeTrue();

    static bool IsText(BsonValue? value) => value is BsonString { Value: "23:59:59.9999999" };

    static bool HasValidator(BsonDocument? options) => options?.Contains("validator") == true;
}

[TimesOfDayAsText]
[FromEvent<ShiftPlanned>]
public record PlannedShift(string Id, TimeOnly Start);
