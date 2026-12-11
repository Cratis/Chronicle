// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_personal_data.and_the_subject_is_erased_in_production.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_personal_data;

/// <summary>
/// A rehearsal protects personal data with the keys of its namespace: it can read production's personal data, its own
/// copy of it, and erasing the subject in production removes access in the rehearsal as well.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_the_subject_is_erased_in_production(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string MemberId = $"member-{Guid.NewGuid():N}";
        public Member? InRehearsalBeforeItsOwnChange;
        public Member? InRehearsalAfterItsOwnChange;
        public Member? InRehearsalAfterErasure;
        public Member? InProductionAfterErasure;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(MemberNamed)];
        public override IEnumerable<Type> Projections => [typeof(MemberProjection)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.Branches.RegisterRehearsal("Staging");
            var projection = EventStore.Projections.GetHandlerFor<MemberProjection>();
            await projection.WaitTillActive();
            var named = await EventStore.EventLog.Append(MemberId, new MemberNamed("Ada Lovelace"));
            await projection.WaitTillReachesEventSequenceNumber(named.SequenceNumber);
        }

        async Task Because()
        {
            var staging = await EventStore.Branches.ForRehearsal("Staging");
            InRehearsalBeforeItsOwnChange = await staging.ReadModels.GetInstanceById<Member>(MemberId);

            var renamed = await staging.EventLog.Append(MemberId, new MemberNamed("Ada King"));
            await staging.Projections.GetHandlerFor<MemberProjection>().WaitTillReachesEventSequenceNumber(renamed.SequenceNumber);
            InRehearsalAfterItsOwnChange = await staging.ReadModels.GetInstanceById<Member>(MemberId);

            await EventStore.PII.DeleteEncryptionKeyFor(MemberId);
            InRehearsalAfterErasure = await staging.ReadModels.GetInstanceById<Member>(MemberId);
            InProductionAfterErasure = await EventStore.ReadModels.GetInstanceById<Member>(MemberId);
        }
    }

    [Fact] void should_read_production_s_personal_data_in_the_rehearsal() => Context.InRehearsalBeforeItsOwnChange!.Name.ShouldEqual("Ada Lovelace");
    [Fact] void should_read_the_rehearsal_s_own_personal_data() => Context.InRehearsalAfterItsOwnChange!.Name.ShouldEqual("Ada King");
    [Fact] void should_remove_access_to_the_rehearsal_s_copy() => Context.InRehearsalAfterErasure!.Name.ShouldEqual(string.Empty);
    [Fact] void should_remove_access_in_production() => Context.InProductionAfterErasure!.Name.ShouldEqual(string.Empty);
}
