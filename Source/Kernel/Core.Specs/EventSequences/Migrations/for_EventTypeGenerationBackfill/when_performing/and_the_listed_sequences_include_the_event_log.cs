// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_the_listed_sequences_include_the_event_log : given.a_backfill
{
    void Establish() => _listedSequences = [EventSequenceId.Log];

    async Task Because() => await Perform();

    [Fact] async Task should_scan_the_event_log_once() => await VerifyScansFromTheBeginning(1);
}
