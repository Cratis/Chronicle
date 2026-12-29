// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.XUnit.Integration.for_KernelFailureGuard;

public class when_the_log_only_incidentally_mentions_lease_loss
{
    const string LeaseDiagnostic = "Single-writer lease lost for private-owner; stopping before storage can admit another writer";

    [Theory]
    [InlineData("Previous diagnostic: " + LeaseDiagnostic + "\n")]
    [InlineData("      \"" + LeaseDiagnostic + "\"\n")]
    [InlineData(LeaseDiagnostic + " (copied)\n")]
    [InlineData("Single-writer lease lost for private-owner\n")]
    [InlineData("Single-writer lease lost for  ; stopping before storage can admit another writer\n")]
    [InlineData(LeaseDiagnostic)]
    public void should_not_report_lease_evidence(string tail)
    {
        var failure = new KernelProcessExited("kernel", 1, tail);

        failure.Message.ShouldNotContain("lease");
    }
}
