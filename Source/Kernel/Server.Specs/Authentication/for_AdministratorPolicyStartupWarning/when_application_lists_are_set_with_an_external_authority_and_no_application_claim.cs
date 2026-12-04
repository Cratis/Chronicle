// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.Authentication.for_AdministratorPolicyStartupWarning;

public class when_application_lists_are_set_with_an_external_authority_and_no_application_claim : given.an_application_claim_configuration
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task should_warn_once_with_setting_names_but_without_client_ids(bool configureEnrollment, bool configureHosted)
    {
        var logger = new RecordingLogger();
        var warning = CreateWarning(logger, configureEnrollment: configureEnrollment, configureHosted: configureHosted);
        await warning.StartAsync(CancellationToken.None);

        var entry = logger.Entries.Single();
        entry.Level.ShouldEqual(LogLevel.Warning);
        entry.Message.ShouldContain("Authentication:ExternalApplicationClaim");
        entry.Message.ShouldContain("Federation:Enrollment:Applications");
        entry.Message.ShouldContain("Federation:Hosted:Applications");
        entry.Message.ShouldNotContain(EnrollmentApplication);
        entry.Message.ShouldNotContain(HostedApplication);
    }
}
