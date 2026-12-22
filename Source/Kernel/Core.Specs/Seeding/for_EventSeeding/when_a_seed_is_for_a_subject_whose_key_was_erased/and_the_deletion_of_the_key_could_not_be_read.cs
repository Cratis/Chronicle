// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Seeding.for_EventSeeding.when_a_seed_is_for_a_subject_whose_key_was_erased;

/// <summary>
/// The error text is the same when the key storage cannot be read. Leaving seeds out then would lose them.
/// </summary>
public class and_the_deletion_of_the_key_could_not_be_read : given.an_event_seeding_grain
{
    SeedingResult _result;

    void Establish() => AppendManyReturns(_ => new AppendManyResult
    {
        CorrelationId = CorrelationId.New(),
        Errors = [new AppendError("Failed to apply schema metadata for a property.")]
    });

    async Task Because() => _result = await _grain.SeedWithResult([AnEntry(0), AnEntry(1)]);

    [Fact] void should_report_the_seeding_as_incomplete() => _result.AllEntriesSeeded.ShouldBeFalse();
    [Fact] void should_not_offer_the_seeds_one_at_a_time() => AppendAttempts.ShouldEqual(1);
    [Fact] void should_not_record_any_seed() => TrackedByEventSource.ShouldBeEmpty();
}
