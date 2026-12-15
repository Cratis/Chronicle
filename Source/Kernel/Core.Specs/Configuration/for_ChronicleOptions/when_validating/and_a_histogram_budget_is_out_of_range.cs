// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;

namespace Cratis.Chronicle.Configuration.for_ChronicleOptions.when_validating;

public class and_a_histogram_budget_is_out_of_range
{
    [Theory]
    [InlineData(0, 10, "Histograms.MaximumBuckets")]
    [InlineData(2_000, 0, "Histograms.TimeoutSeconds")]
    [InlineData(2_000, int.MaxValue, "Histograms.TimeoutSeconds")]
    void should_reject_the_configuration(int maximumBuckets, int timeoutSeconds, string invalidMember)
    {
        var options = new ChronicleOptions { Histograms = new() { MaximumBuckets = maximumBuckets, TimeoutSeconds = timeoutSeconds } };

        options.Validate(new ValidationContext(options)).ShouldContain(error => error.MemberNames.Contains(invalidMember));
    }
}
