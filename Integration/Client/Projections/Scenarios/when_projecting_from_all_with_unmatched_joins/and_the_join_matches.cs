// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using context = Cratis.Chronicle.Integration.Projections.Scenarios.when_projecting_from_all_with_unmatched_joins.and_the_join_matches.context;

namespace Cratis.Chronicle.Integration.Projections.Scenarios.when_projecting_from_all_with_unmatched_joins;

[Collection(ChronicleCollection.Name)]
public class and_the_join_matches(context context) : Given<context>(context)
{
    public class context(ChronicleFixture chronicleFixture) : given.a_projection_and_events_appended_to_it<LinkedThingProjection, LinkedThing>(chronicleFixture)
    {
        public EventSourceId StartedId = new(Guid.NewGuid());
        public EventSourceId LinkerId = new(Guid.NewGuid());
        public Guid LinkId = Guid.NewGuid();
        public override IEnumerable<Type> EventTypes => [typeof(ThingStarted), typeof(ThingLinked)];

        void Establish()
        {
            EventSourceId = StartedId;
            ReadModelId = StartedId;
            EventsWithEventSourceIdToAppend.Add(new(StartedId, new ThingStarted(LinkId)));
            EventsWithEventSourceIdToAppend.Add(new(LinkerId, new ThingLinked(LinkId)));
        }

        public async Task<bool> LinkerHasReadModel() => (await GetReadModel(LinkerId)) is not null;
    }

    [Fact(Skip = "A count through a matched join ignores the existing value, see #7047")] void should_count_both_events_on_the_matched_read_model() => Context.Result.EventCount.ShouldEqual(2);
    [Fact] async Task should_not_create_a_read_model_for_the_linking_event_source() => (await Context.LinkerHasReadModel()).ShouldBeFalse();
}
