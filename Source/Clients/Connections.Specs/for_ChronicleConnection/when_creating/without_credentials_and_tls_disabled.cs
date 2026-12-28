// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_creating;

public class without_credentials_and_tls_disabled : Specification
{
    Exception _error;
    bool _skipsCompatibilityCheck;

    void Because() => _error = Catch.Exception(() =>
    {
        using var connection = new ChronicleConnection(
            new ChronicleConnectionString("chronicle://localhost:35001/?disableTls=true"),
            1,
            null,
            null,
            Substitute.For<IConnectionLifecycle>(),
            new Cratis.Tasks.TaskFactory(),
            Substitute.For<ICorrelationIdAccessor>(),
            NullLoggerFactory.Instance,
            CancellationToken.None,
            NullLogger<ChronicleConnection>.Instance,
            skipTlsValidation: true,
            skipCompatibilityCheck: true,
            skipKeepAlive: true);
        _skipsCompatibilityCheck = ((IKernelCompatibilityCheck)connection).IsSkipped;
    });

    [Fact] void should_create_the_connection() => _error.ShouldBeNull();
    [Fact] void should_report_that_compatibility_checking_is_skipped() => _skipsCompatibilityCheck.ShouldBeTrue();
}
