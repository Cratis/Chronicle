// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationEnrollmentStatus;

/// <summary>
/// Code written against an earlier client may name the subpatterns of a positional pattern, which only compiles when the
/// Deconstruct parameter names match the names that client generated.
/// </summary>
public class when_matching_with_named_positional_patterns : Specification
{
    FederationEnrollmentStatus _status;
    bool _matchesEnrollmentShape;
    bool _matchesSessionShape;

    void Establish() => _status = new(true, "identity", "serial", null, null, "endpoint", "fingerprint", false, true, null, "failure", true);

    void Because()
    {
        _matchesEnrollmentShape = _status is FederationEnrollmentStatus(Enrolled: true, Identity: "identity", _, _, _, _, _, Expired: false);
        _matchesSessionShape = _status is FederationEnrollmentStatus(Enrolled: true, _, _, _, _, _, _, _, Connected: true, LastExchange: null, LastError: "failure");
    }

    [Fact] void should_match_the_shape_published_with_the_enrollment() => _matchesEnrollmentShape.ShouldBeTrue();
    [Fact] void should_match_the_shape_published_with_the_session_state() => _matchesSessionShape.ShouldBeTrue();
}
