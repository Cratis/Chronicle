// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Recommendations.for_PerformRecommendation.when_handling;

public class and_it_fails_for_another_reason : given.a_perform_recommendation_command
{
    void Establish() => _manager.Perform(_recommendationId).Returns(Task.FromException(new TimeoutException()));

    async Task Because() => _result = await Perform();

    [Fact] void should_report_the_exception() => _result.HasExceptions.ShouldBeTrue();
    [Fact] void should_not_report_a_validation_error() => _result.ValidationResults.ShouldBeEmpty();
}
