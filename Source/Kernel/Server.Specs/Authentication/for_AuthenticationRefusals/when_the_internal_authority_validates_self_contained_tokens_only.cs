// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Validation;

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals;

public class when_the_internal_authority_validates_self_contained_tokens_only : given.an_internal_authority
{
    OpenIddictValidationOptions _options;

    void Because() => _options = _authentication.ServiceProvider.GetRequiredService<IOptionsMonitor<OpenIddictValidationOptions>>().CurrentValue;

    [Fact] void should_not_validate_token_entries() => _options.EnableTokenEntryValidation.ShouldBeFalse();
    [Fact] void should_not_validate_authorization_entries() => _options.EnableAuthorizationEntryValidation.ShouldBeFalse();
}
