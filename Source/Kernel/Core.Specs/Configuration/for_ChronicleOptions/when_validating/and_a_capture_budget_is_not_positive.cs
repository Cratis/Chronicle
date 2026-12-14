// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;

namespace Cratis.Chronicle.Configuration.for_ChronicleOptions.when_validating;

public class and_a_capture_budget_is_not_positive : Specification
{
    [Theory]
    [InlineData(0, 1, nameof(CapturesOptions.MaximumResponseBytes))]
    [InlineData(1, -1, nameof(CapturesOptions.MaximumSnapshotBytes))]
    public void should_reject_the_budget(int response, int snapshot, string member)
    {
        var options = new ChronicleOptions { Captures = new() { MaximumResponseBytes = response, MaximumSnapshotBytes = snapshot } };

        var errors = options.Validate(new ValidationContext(options));

        errors.ShouldContain(error => error.MemberNames.Contains($"Captures.{member}"));
    }
}
