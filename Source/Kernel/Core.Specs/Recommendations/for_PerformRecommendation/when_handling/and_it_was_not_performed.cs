// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Recommendations.for_PerformRecommendation.when_handling;

public class and_it_was_not_performed : given.a_perform_recommendation_command
{
    const string Reason = "The replay was not started.";

    void Establish() => _manager.Perform(_recommendationId).Returns(Task.FromException(new RecommendationNotPerformed(Reason)));

    async Task Because() => _result = await Perform();

    [Fact] void should_fail() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_not_report_an_exception() => _result.HasExceptions.ShouldBeFalse();
    [Fact] void should_show_the_reason_as_a_validation_error() => _result.ValidationResults.Single().Message.ShouldEqual(Reason);
}
