// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Security.for_ExternalApplicationClaimValidation;

public class when_a_claim_is_set_for_the_internal_authority : given.a_validation
{
    void Because() => _result = _validation.Validate(null, Options(new ExternalApplicationClaim { Type = "idtyp", Value = "app" }, authority: null));

    [Fact] void should_fail() => _result.Failed.ShouldBeTrue();
}
