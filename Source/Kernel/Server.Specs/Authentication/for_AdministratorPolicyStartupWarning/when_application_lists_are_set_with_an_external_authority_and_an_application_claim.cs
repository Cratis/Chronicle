// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication.for_AdministratorPolicyStartupWarning;

public class when_application_lists_are_set_with_an_external_authority_and_an_application_claim : given.an_application_claim_configuration
{
    Task Because() => CreateWarning(_logger, AuthenticationOptions(claim: AppOnly)).StartAsync(CancellationToken.None);

    [Fact] void should_not_warn_about_the_application_claim() => _logger.Entries.Exists(entry => entry.Message.Contains("ExternalApplicationClaim", StringComparison.Ordinal)).ShouldBeFalse();
}
