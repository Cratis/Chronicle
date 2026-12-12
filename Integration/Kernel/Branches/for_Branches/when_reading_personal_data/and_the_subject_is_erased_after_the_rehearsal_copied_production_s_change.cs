// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Registrations;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_personal_data.and_the_subject_is_erased_after_the_rehearsal_copied_production_s_change.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_personal_data;

/// <summary>
/// A rehearsal took a member over, and copied production's later change of the member's name. Erasing the member in
/// production removes access to the rehearsal's copy, and a replay of the rehearsal cannot read the name back from the
/// copied events or from production's events it reads, while another member's name is read back as before.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_the_subject_is_erased_after_the_rehearsal_copied_production_s_change(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        public string MemberId = $"member-{Guid.NewGuid():N}";
        public string OtherMemberId = $"other-{Guid.NewGuid():N}";
        public string Joined = $"joined-{Guid.NewGuid():N}";
        public Member? BeforeErasure;
        public Member? AfterErasure;
        public Member? AfterReplay;
        public Member? OtherAfterReplay;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(MemberNamed)];
        public override IEnumerable<Type> Projections => [typeof(MemberProjection)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.Branches.RegisterRehearsal("Erased");
            var projection = EventStore.Projections.GetHandlerFor<MemberProjection>();
            await projection.WaitTillActive();
            await EventStore.EventLog.Append(OtherMemberId, new MemberNamed("Grace Hopper"));
            var named = await EventStore.EventLog.Append(MemberId, new MemberNamed("Ada Lovelace"));
            await projection.WaitTillReachesEventSequenceNumber(named.SequenceNumber);
        }

        async Task Because()
        {
            var production = EventStore.Projections.GetHandlerFor<MemberProjection>();
            var rehearsal = await EventStore.Branches.ForRehearsal("Erased");
            var inRehearsal = rehearsal.Projections.GetHandlerFor<MemberProjection>();
            var replays = new ScopedReplays(Services, rehearsal, production.Id.Value);

            var renamed = await rehearsal.EventLog.Append(MemberId, new MemberNamed("Ada King"));
            await inRehearsal.WaitTillReachesEventSequenceNumber(renamed.SequenceNumber);
            var changed = await EventStore.EventLog.Append(MemberId, new MemberNamed("Ada Byron"));
            await production.WaitTillReachesEventSequenceNumber(changed.SequenceNumber);
            var joined = await rehearsal.EventLog.Append(Joined, new MemberNamed("Charles Babbage"));
            await inRehearsal.WaitTillReachesEventSequenceNumber(joined.SequenceNumber);
            BeforeErasure = await rehearsal.ReadModels.GetInstanceById<Member>(MemberId);

            await EventStore.PII.DeleteEncryptionKeyFor(MemberId);
            AfterErasure = await rehearsal.ReadModels.GetInstanceById<Member>(MemberId);

            await replays.Replay();
            await replays.WaitTillReplayed(() => replays.HoldsItsOwn(OtherMemberId));
            AfterReplay = await rehearsal.ReadModels.GetInstanceById<Member>(MemberId);
            OtherAfterReplay = await rehearsal.ReadModels.GetInstanceById<Member>(OtherMemberId);
        }
    }

    [Fact] void should_have_applied_production_s_change_to_the_rehearsal_s_copy() => Context.BeforeErasure!.Name.ShouldEqual("Ada Byron");
    [Fact] void should_remove_access_to_the_rehearsal_s_copy() => Context.AfterErasure!.Name.ShouldEqual(string.Empty);
    [Fact] void should_not_read_the_name_back_when_replaying() => Context.AfterReplay!.Name.ShouldEqual(string.Empty);
    [Fact] void should_read_another_member_s_name_back_when_replaying() => Context.OtherAfterReplay!.Name.ShouldEqual("Grace Hopper");
}
