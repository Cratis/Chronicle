// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Server.Authentication.for_AdministratorPolicyStartupWarning.given;

public class an_application_claim_configuration : Specification
{
    protected const string ExternalAuthorityUrl = "https://identity.example";
    protected const string EnrollmentApplication = "billing-app";
    protected const string HostedApplication = "operator-app";
    protected static readonly ExternalApplicationClaim AppOnly = new() { Type = "idtyp", Value = "app" };
    protected readonly RecordingLogger _logger = new();

    protected static Configuration.Authentication AuthenticationOptions(
        string? authority = ExternalAuthorityUrl,
        ExternalApplicationClaim? claim = null,
        bool enabled = true) => new()
    {
        Enabled = enabled,
        EnforceAdministratorPolicyForOperations = true,
        EnforceDestructiveOperations = true,
        Authority = authority,
        ExternalApplicationClaim = claim
    };

    protected static AdministratorPolicyStartupWarning CreateWarning(
        RecordingLogger logger,
        Configuration.Authentication? authentication = null,
        bool configureEnrollment = true,
        bool configureHosted = true) => new(
        Options.Create(new ChronicleOptions
        {
            Authentication = authentication ?? AuthenticationOptions(),
            Federation = new()
            {
                Enrollment = new() { Applications = configureEnrollment ? [EnrollmentApplication] : [] },
                Hosted = new() { Applications = configureHosted ? [HostedApplication] : [] }
            }
        }),
        logger);

    protected sealed class RecordingLogger : ILogger<AdministratorPolicyStartupWarning>
    {
        public List<(LogLevel Level, string? EventName, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, eventId.Name, formatter(state, exception)));
    }
}
