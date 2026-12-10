// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Federation.given;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_a_namespace_is_recreated_before_a_stage_can_be_reissued
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_issue_the_old_removal_effect(bool retryAfterFailure)
    {
        EventStoreNamespaceName name = "tenant";
        var clock = new TimerClock();
        var now = clock.GetUtcNow();
        var attempt = NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), now)
            .BeginRemoval(Guid.NewGuid(), now)
            .BeginAttempt(now) with { Stage = NamespaceRemovalStage.VerifyDropped };
        var previous = retryAfterFailure ? attempt.FailAttempt("Overdue", now) : attempt.DeferStage("Waiting");
        if (previous.RetryAt is { } retryAt) clock.Advance(retryAt - now);

        var replacement = NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), clock.GetUtcNow()) with { Revision = previous.Revision + 10 };
        var current = previous;
        var storage = Substitute.For<INamespaceLifecycleStorage>();
        storage.Get(name).Returns(_ => Task.FromResult<NamespaceLifecycle?>(current));
        storage.TryWrite(name, Arg.Any<long?>(), Arg.Any<NamespaceLifecycle>()).Returns(call =>
        {
            // The wake read the old attempt, but the name has been reused before it could record its intent.
            current = replacement;
            if (call.ArgAt<long?>(1) != current.Revision) return Task.FromResult(false);
            current = call.ArgAt<NamespaceLifecycle>(2);
            return Task.FromResult(true);
        });
        var effects = new List<NamespaceRemovalStage>();
        var recovery = new NamespaceRemovalRecovery(storage, ExecuteStage, clock);

        var observed = await recovery.Tick(name);

        effects.ShouldBeEmpty();
        observed.ShouldEqual(replacement);

        Task<NamespaceRemovalStageOutcome> ExecuteStage(NamespaceLifecycle state)
        {
            effects.Add(state.Stage);
            return Task.FromResult(NamespaceRemovalStageOutcome.Completed);
        }
    }
}
