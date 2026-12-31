// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Projections.ModelBound;
using context = Cratis.Chronicle.Integration.Projections.Scenarios.ModelBound.when_projecting_children_with_a_composite_key.and_the_key_holds_a_number.context;

namespace Cratis.Chronicle.Integration.Projections.Scenarios.ModelBound.when_projecting_children_with_a_composite_key;

[Collection(ChronicleCollection.Name)]
public class and_the_key_holds_a_number(context context) : Given<context>(context)
{
    static readonly NumberedPullRequestIdentity _updated = new("octo", "library", 7);
    static readonly NumberedPullRequestIdentity _otherOwner = new("other", "library", 7);
    static readonly NumberedPullRequestIdentity _otherRepository = new("octo", "tools", 7);
    static readonly NumberedPullRequestIdentity _otherNumber = new("octo", "library", 8);

    [Fact] void should_keep_exactly_one_child_per_key_before_replay() => Context.BeforeReplay.Select(item => item.Id).ShouldContainOnly([_updated, _otherOwner, _otherRepository, _otherNumber]);
    [Fact] void should_keep_exactly_one_child_per_key_after_replay() => Context.AfterReplay.Select(item => item.Id).ShouldContainOnly([_updated, _otherOwner, _otherRepository, _otherNumber]);
    [Fact] void should_replay_the_update_to_the_matching_child() => Context.AfterReplay.Single(item => item.Id == _updated).Title.ShouldEqual("Updated");
    [Fact] void should_remove_only_the_child_matching_both_parts() => Context.AfterRemoval.Select(item => item.Id).ShouldContainOnly([_otherOwner, _otherRepository, _otherNumber]);

    public class context(ChronicleFixture fixture) : Specification(fixture)
    {
        static readonly Guid _dashboardId = Guid.Parse("b1a0c7d4-6f0e-4d36-9b07-2a51f3c8e9d2");

        public IReadOnlyList<NumberedTrackedPullRequest> BeforeReplay = [];
        public IReadOnlyList<NumberedTrackedPullRequest> AfterReplay = [];
        public IReadOnlyList<NumberedTrackedPullRequest> AfterRemoval = [];

        public override IEnumerable<Type> EventTypes => [typeof(NumberedDashboardOpened), typeof(NumberedPullRequestRecorded), typeof(NumberedPullRequestRenamed), typeof(NumberedPullRequestForgotten)];

        public override IEnumerable<Type> ModelBoundProjections => [typeof(NumberedPullRequestDashboard)];

        async Task Because()
        {
            var projectionId = EventStore.Projections.GetProjectionIdForModel<NumberedPullRequestDashboard>();
            var handler = EventStore.Projections.GetAllHandlers().Single(candidate => candidate.Id == projectionId);
            await handler.WaitTillSubscribed();
            var committed = await EventStore.EventLog.AppendMany(History());
            var last = committed.SequenceNumbers.Last();
            await handler.WaitTillReachesEventSequenceNumber(last);
            BeforeReplay = await ReadChildren();

            var replayJobId = await EventStore.Projections.Replay(projectionId);
            await EventStore.Jobs.WaitTillJobCompletesOrIsDeleted(replayJobId);
            await handler.WaitTillSubscribed();
            await handler.WaitTillActive();
            await handler.WaitTillReachesEventSequenceNumber(last);
            AfterReplay = await ReadChildren();

            var removal = await EventStore.EventLog.Append(_dashboardId, new NumberedPullRequestForgotten(_updated.Owner, _updated.Repository, _updated.Number));
            await handler.WaitTillReachesEventSequenceNumber(removal.SequenceNumber);
            AfterRemoval = await ReadChildren();
        }

        static IEnumerable<EventForEventSourceId> History() =>
        [
            Wrap(new NumberedDashboardOpened()),
            Wrap(new NumberedPullRequestRecorded(_updated.Owner, _updated.Repository, _updated.Number, "Initial")),
            Wrap(new NumberedPullRequestRecorded(_otherOwner.Owner, _otherOwner.Repository, _otherOwner.Number, "Other owner")),
            Wrap(new NumberedPullRequestRecorded(_otherRepository.Owner, _otherRepository.Repository, _otherRepository.Number, "Other repository")),
            Wrap(new NumberedPullRequestRecorded(_otherNumber.Owner, _otherNumber.Repository, _otherNumber.Number, "Other number")),
            Wrap(new NumberedPullRequestRenamed(_updated.Owner, _updated.Repository, _updated.Number, "Updated"))
        ];

        static EventForEventSourceId Wrap(object @event) => new(_dashboardId, @event, Causation.Unknown());

        async Task<IReadOnlyList<NumberedTrackedPullRequest>> ReadChildren() =>
            (await EventStore.ReadModels.GetInstanceById<NumberedPullRequestDashboard>(_dashboardId.ToString())).PullRequests.ToArray();
    }

    [EventType]
    public record NumberedDashboardOpened;

    [EventType]
    public record NumberedPullRequestRecorded(string Owner, string Repository, int Number, string Title);

    [EventType]
    public record NumberedPullRequestRenamed(string Owner, string Repository, int Number, string Title);

    [EventType]
    public record NumberedPullRequestForgotten(string Owner, string Repository, int Number);

    public record NumberedPullRequestIdentity(string Owner, string Repository, int Number);

    public record NumberedTrackedPullRequest([Key] NumberedPullRequestIdentity Id, string Title);

    [FromEvent<NumberedDashboardOpened>]
    public record NumberedPullRequestDashboard(
        Guid Id,
        [ChildrenFrom<NumberedPullRequestRecorded>(CompositeKey = new[] { nameof(NumberedPullRequestRecorded.Owner), nameof(NumberedPullRequestRecorded.Repository), nameof(NumberedPullRequestRecorded.Number) })]
        [ChildrenFrom<NumberedPullRequestRenamed>(CompositeKey = new[] { nameof(NumberedPullRequestRenamed.Owner), nameof(NumberedPullRequestRenamed.Repository), nameof(NumberedPullRequestRenamed.Number) })]
        [RemovedWith<NumberedPullRequestForgotten>(CompositeKey = new[] { nameof(NumberedPullRequestForgotten.Owner), nameof(NumberedPullRequestForgotten.Repository), nameof(NumberedPullRequestForgotten.Number) })]
        IEnumerable<NumberedTrackedPullRequest> PullRequests);
}
