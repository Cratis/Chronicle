// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_no_generation_is_registered_during_the_scan : given.a_backfill
{
    async Task Because() => await Perform();

    [Fact] async Task should_scan_the_events_once() => await VerifyScansFromTheBeginning(1);
}
