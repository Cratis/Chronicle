// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using context = Cratis.Chronicle.Integration.Projections.Scenarios.when_projecting_from_all_with_unmatched_joins.and_the_join_matches_nothing.context;

namespace Cratis.Chronicle.Integration.Projections.Scenarios.when_projecting_from_all_with_unmatched_joins;

[Collection(ChronicleCollection.Name)]
public class and_the_join_matches_nothing(context context) : Given<context>(context)
{
    public class context(ChronicleFixture chronicleFixture) : given.a_projection_and_events_appended_to_it<LinkedThingProjection, LinkedThing>(chronicleFixture)
    {
        public EventSourceId StartedId = new(Guid.NewGuid());
        public EventSourceId UnrelatedId = new(Guid.NewGuid());
        public override IEnumerable<Type> EventTypes => [typeof(ThingStarted), typeof(ThingLinked)];

        void Establish()
        {
            EventSourceId = UnrelatedId;
            ReadModelId = UnrelatedId;
            EventsWithEventSourceIdToAppend.Add(new(StartedId, new ThingStarted(Guid.NewGuid())));
            EventsWithEventSourceIdToAppend.Add(new(UnrelatedId, new ThingLinked(Guid.NewGuid())));
        }

        public Task<LinkedThing> Started() => GetReadModel(StartedId);
    }

    [Fact] void should_create_a_read_model_for_the_unmatched_event_source() => Context.Result.ShouldNotBeNull();
    [Fact] void should_use_the_unmatched_event_source_identity() => Context.Result.Id.ToString().ShouldEqual(Context.UnrelatedId.Value);
    [Fact] void should_count_the_unmatched_event_once() => Context.Result.EventCount.ShouldEqual(1);
    [Fact] async Task should_leave_the_started_read_model_counting_only_its_own_event() => (await Context.Started()).EventCount.ShouldEqual(1);
}
