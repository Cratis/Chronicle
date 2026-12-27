// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using Cratis.Chronicle.Compliance;

namespace Cratis.Chronicle.ProtectedValues.for_UnrecoverableProtectedValueReporter;

public class when_rebuilding_an_unrecoverable_failure : Specification
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void should_retain_the_recorded_revision_provenance(bool recorded)
    {
        var failure = new EncryptionKeyUnwrapFailed(new CryptographicException()) { UnrecoverableAttempts = 1, RevisionWasRecorded = recorded };

        var unrecoverable = UnrecoverableProtectedValueReporter.Find(new InvalidOperationException(string.Empty, failure));

        unrecoverable!.RevisionWasRecorded.ShouldEqual(recorded);
    }
}
