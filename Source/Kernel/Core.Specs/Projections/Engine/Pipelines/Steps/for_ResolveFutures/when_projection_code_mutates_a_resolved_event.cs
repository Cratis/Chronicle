// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_projection_code_mutates_a_resolved_event : given.a_resolve_futures_step_over_a_real_grain
{
    const string Mutation = "mutatedByProjectionCode";
    int _seenMutatedOnEntry;
    int _attempts;

    async Task Establish()
    {
        _onChildNext = context =>
        {
            var content = (IDictionary<string, object?>)context.Event.Content;
            _attempts++;
            if (content.ContainsKey(Mutation)) _seenMutatedOnEntry++;
            content[Mutation] = true;
            throw new InvalidOperationException("Child cannot resolve yet");
        };
        await _grain.AddFuture(FutureAt(1));
    }

    async Task Because()
    {
        await _step.Perform(_projection, _context);
        await _step.Perform(_projection, _context);
    }

    [Fact] void should_attempt_the_future_again() => _attempts.ShouldBeGreaterThan(1);
    [Fact] void should_always_hand_over_the_original_content() => _seenMutatedOnEntry.ShouldEqual(0);
    [Fact] void should_keep_the_cached_content_unchanged() => ((IDictionary<string, object?>)_tracker.Futures.Single().Event.Content).ContainsKey(Mutation).ShouldBeFalse();
}
