// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.Concurrency.for_ConcurrencyValidator.when_validating_in_a_branch;

public class and_the_origin_moved_past_the_expectation_before_the_fork : given.a_concurrency_validator_of_a_branch
{
    Option<ConcurrencyViolation> _result;

    void Establish() => OriginTailIs(30UL);

    async Task Because() => _result = await _validator.Validate(_eventSourceId, ExpectingAt(20UL));

    [Fact] void should_report_a_violation() => _result.HasValue.ShouldBeTrue();
    [Fact] void should_report_the_origin_tail() => _result.GetValue().ActualSequenceNumber.Value.ShouldEqual(30UL);
}
