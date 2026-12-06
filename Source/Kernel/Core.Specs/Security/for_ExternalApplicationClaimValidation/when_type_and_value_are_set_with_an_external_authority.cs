// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Security.for_ExternalApplicationClaimValidation;

public class when_type_and_value_are_set_with_an_external_authority : given.a_validation
{
    void Because() => _result = _validation.Validate(null, Options(new ExternalApplicationClaim { Type = "idtyp", Value = "app" }));

    [Fact] void should_succeed() => _result.Succeeded.ShouldBeTrue();
}
