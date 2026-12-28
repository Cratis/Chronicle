// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_computing_definition_digests;

public class and_unmatched_join_fallback_is_on : given.a_definition
{
    string _fingerprint;
    string _otherFingerprint;

    void Establish() => _other = _definition with { FromEvery = _definition.FromEvery with { UnmatchedJoinFallback = true } };

    void Because()
    {
        Compute();
        _fingerprint = ProjectionFactory.DefinitionFingerprintFor(_definition);
        _otherFingerprint = ProjectionFactory.DefinitionFingerprintFor(_other);
    }

    [Fact] void should_change_the_digest() => _otherDigest.ShouldNotEqual(_digest);
    [Fact] void should_change_the_fingerprint() => _otherFingerprint.ShouldNotEqual(_fingerprint);
}
