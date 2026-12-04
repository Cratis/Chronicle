// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.Copy.for_CopyEventSourceEventsStep;

public class when_copying_a_server_owned_type_to_system : given.the_job_step
{
    protected override EventSequenceId Destination => EventSequenceId.System;

    async Task Because() => await Perform();

    [Fact] void should_fail_the_copy() => _result.TryGetException(out _).ShouldBeTrue();
    [Fact] void should_not_append_the_events() => _appended.ShouldBeEmpty();
}
