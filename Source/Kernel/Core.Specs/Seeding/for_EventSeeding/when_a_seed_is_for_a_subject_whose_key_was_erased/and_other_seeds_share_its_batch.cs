// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Seeding.for_EventSeeding.when_a_seed_is_for_a_subject_whose_key_was_erased;

/// <summary>
/// The event sequence refuses a whole batch when it cannot protect one of its events. The other seeds in the
/// batch have nothing to do with that subject, so they still have to land.
/// </summary>
public class and_other_seeds_share_its_batch : given.an_event_seeding_grain
{
    static readonly SeedingEntry _refused = AnEntry(1);

    List<EventSourceId> _appended;
    SeedingResult _result;

    void Establish()
    {
        _appended = [];
        _eventSequence.AppendMany(
            Arg.Any<IEnumerable<EventToAppend>>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Concepts.Auditing.Causation>>(),
            Arg.Any<Concepts.Identities.Identity>(),
            Arg.Any<ConcurrencyScopes>())
            .Returns(call =>
            {
                var sources = call.Arg<IEnumerable<EventToAppend>>().Select(_ => _.EventSourceId).ToArray();
                if (sources.Contains(_refused.EventSourceId))
                {
                    return Task.FromResult(new AppendManyResult
                    {
                        CorrelationId = CorrelationId.New(),
                        Errors = [new AppendError("Failed to apply schema metadata for a property.")],
                        RefusedByErasedKey = true
                    });
                }

                _appended.AddRange(sources);
                return Task.FromResult(ASuccessfulResult());
            });
    }

    async Task Because() => _result = await _grain.SeedWithResult([AnEntry(0), _refused, AnEntry(2)]);

    [Fact] void should_append_the_other_seeds() => _appended.ShouldContainOnly([AnEntry(0).EventSourceId, AnEntry(2).EventSourceId]);
    [Fact] void should_record_only_the_other_seeds() => TrackedByEventSource.Select(_ => _.EventSourceId).ShouldContainOnly([AnEntry(0).EventSourceId, AnEntry(2).EventSourceId]);
    [Fact] void should_report_the_seeding_as_complete() => _result.AllEntriesSeeded.ShouldBeTrue();
}
