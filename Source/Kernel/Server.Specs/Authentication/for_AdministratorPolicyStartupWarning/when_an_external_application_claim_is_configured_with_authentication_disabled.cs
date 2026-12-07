// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.Authentication.for_AdministratorPolicyStartupWarning;

public class when_an_external_application_claim_is_configured_with_authentication_disabled : given.an_application_claim_configuration
{
    const string ConfiguredValue = "application-token-marker";

    Task Because() => CreateWarning(_logger, AuthenticationOptions(claim: new() { Type = "idtyp", Value = ConfiguredValue }, enabled: false)).StartAsync(CancellationToken.None);

    [Fact] void should_warn_once() => _logger.Entries.Single(entry => entry.EventName == "WarnApplicationClaimIgnored").Level.ShouldEqual(LogLevel.Warning);
    [Fact] void should_not_log_the_claim_value() => _logger.Entries.Exists(entry => entry.Message.Contains(ConfiguredValue, StringComparison.Ordinal)).ShouldBeFalse();
}
