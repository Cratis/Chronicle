// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Recommendations;
using Cratis.Chronicle.Jobs;
using context = Cratis.Chronicle.Integration.Projections.Scenarios.when_removing_child_collection.and_reregistering_after_the_child_collection_was_removed.context;

namespace Cratis.Chronicle.Integration.Projections.Scenarios.when_removing_child_collection;

/// <summary>
/// Reproduces the production failure behind https://github.com/Cratis/Chronicle/issues/3722: a client first
/// registers a projection with two child collections, a later client build re-registers it with one of the
/// child collections removed. The stored definition must follow the change, automatic replay must rebuild
/// the read model, and the observer subscriber must be able to build its pipeline and keep projecting.
/// </summary>
/// <param name="context">The context for the specification.</param>
[Collection(ChronicleCollection.Name)]
public class and_reregistering_after_the_child_collection_was_removed(context context) : Given<context>(context)
{
    public class context(ChronicleFixture chronicleFixture) : given.a_projection_and_events_appended_to_it<ConversationProjection, Conversation>(chronicleFixture)
    {
        public Conversation ResultAfterReregistration;
        public Contracts.Projections.ProjectionDefinition StoredDefinition;
        public IEnumerable<RecommendationDetailsResponse> Recommendations;
        public CommentAdded SecondComment;

        public override IEnumerable<Type> EventTypes => [typeof(ConversationStarted), typeof(CommentAdded), typeof(ReactionGiven)];

        protected override void ConfigureServices(IServiceCollection services)
        {
            ConversationProjection.WithReactions = true;
            services.AddSingleton(new ConversationProjection());
        }

        public string StoredDefinitionDescription =>
            $"Read definition {StoredDefinition.Identifier} (event sequence {StoredDefinition.EventSequenceId}, read model {StoredDefinition.ReadModel}) still containing children [{string.Join(", ", StoredDefinition.Children.Keys)}]";

        public bool HasChild(string name) => StoredDefinition.Children.Keys.Any(key => key.Equals(name, StringComparison.OrdinalIgnoreCase));

        void Establish()
        {
            EventsToAppend.Add(new ConversationStarted("The conversation"));
            EventsToAppend.Add(new CommentAdded(Guid.NewGuid(), "First comment"));
            EventsToAppend.Add(new ReactionGiven(Guid.NewGuid(), "thumbs-up"));
            SecondComment = new CommentAdded(Guid.NewGuid(), "Second comment");
        }

        async Task Because()
        {
            // Simulate the production sequence: the projection-related grains go idle and deactivate,
            // then a new client build re-registers the projection without the child collection.
            await WaitForClientRegistration();

            await DeactivateAllGrains();

            ConversationProjection.WithReactions = false;
            await EventStore.Projections.Discover();
            await EventStore.Projections.Register();

            // A replay job is a transient artifact: it is removed the moment it completes. Replaying two events
            // against a fast database can finish before the first poll here looks, so requiring the job to be
            // caught made this specification depend on losing that race. What it is actually about - that the
            // changed definition is replayed automatically - is asserted below, from the rebuilt read model and
            // the absence of a recommendation. The job is still caught when it is there, because a replay that
            // fails carries the reason, and that reason is gone once the job is.
            var replayJobs = await EventStore.Jobs.TryFindJobsOfType("ReplayObserver");
            foreach (var job in replayJobs)
            {
                var completedJob = await EventStore.Jobs.WaitTillJobCompletesOrIsDeleted(job.Id);
                if (completedJob is null || completedJob.Status == JobStatus.CompletedSuccessfully)
                {
                    continue;
                }

                // The status alone does not say why a replay failed, and the job is gone by the time the spec reports.
                var failures = (await completedJob.GetJobSteps())
                    .SelectMany(step => step.StatusChanges.SelectMany(change => change.ExceptionMessages));
                Assert.Fail($"Replay {job.Id} completed as {completedJob.Status}: {string.Join("; ", failures)}");
            }
            await Projection.WaitTillSubscribed();

            var appendResult = await EventStore.EventLog.Append(EventSourceId, SecondComment);
            await Projection.WaitTillReachesEventSequenceNumber(appendResult.SequenceNumber);
            ResultAfterReregistration = await GetReadModel(EventSourceId);

            var servicesAccessor = (IChronicleServicesAccessor)EventStore.Connection;
            var projectionId = EventStore.Projections.GetProjectionIdForModel<Conversation>();

            // None of the waits above proves which definition revision the read returns, so read until the removed
            // child is gone, bounded. A definition that never converges stays visible in the failing assertion.
            var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
            while (true)
            {
                var definitions = await servicesAccessor.Services.Projections.GetAllDefinitions(new() { EventStore = EventStore.Name });
                StoredDefinition = definitions.Single(definition => definition.Identifier == projectionId.Value);
                if (!HasChild("reactions") || DateTimeOffset.UtcNow >= deadline)
                {
                    break;
                }

                // Task.Delay: poll interval while waiting for the stored definition to drop the removed child, bounded by the deadline.
                await Task.Delay(100);
            }

            Recommendations = await servicesAccessor.Services.Recommendations.GetRecommendations(new() { EventStore = EventStore.Name, Namespace = EventStore.Namespace }).EnsureSuccess();
        }
    }

    [Fact] void should_keep_projecting_after_reregistration() => Context.ResultAfterReregistration.ShouldNotBeNull();
    [Fact] void should_project_the_comment_added_after_reregistration() => Context.ResultAfterReregistration.Comments.Select(comment => comment.Text).ShouldContain(Context.SecondComment.Text);
    [Fact] void should_store_the_definition_without_the_removed_child()
    {
        if (Context.HasChild("reactions"))
        {
            Assert.Fail($"The stored definition still contains the removed child after waiting 10 s. {Context.StoredDefinitionDescription}");
        }
    }
    [Fact] void should_keep_the_remaining_child_in_the_stored_definition() => Context.StoredDefinition.Children.Keys.Any(key => key.Equals("comments", StringComparison.OrdinalIgnoreCase)).ShouldBeTrue();
    [Fact] void should_preserve_the_existing_comment_without_duplicates() => Context.ResultAfterReregistration.Comments.Count().ShouldEqual(2);
    [Fact] void should_not_require_manual_replay_for_the_changed_definition() => Context.Recommendations.ShouldBeEmpty();
}
