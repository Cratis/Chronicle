// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_computing_definition_digests;

public class and_unmatched_join_fallback_is_explicitly_off : given.a_definition
{
    string _fingerprint;
    string _otherFingerprint;

    void Establish() => _other = _definition with { FromEvery = _definition.FromEvery with { UnmatchedJoinFallback = false } };

    void Because()
    {
        Compute();
        _fingerprint = ProjectionFactory.DefinitionFingerprintFor(_definition);
        _otherFingerprint = ProjectionFactory.DefinitionFingerprintFor(_other);
    }

    [Fact] void should_keep_the_digest_unchanged() => _otherDigest.ShouldEqual(_digest);
    [Fact] void should_keep_the_golden_digest() => _otherDigest.Value.ShouldEqual("586A6433F33683683E2637A2188042544D1423788E9A8DDB1B2D0AECAA7C1488");
    [Fact] void should_keep_the_fingerprint_unchanged() => _otherFingerprint.ShouldEqual(_fingerprint);
}
