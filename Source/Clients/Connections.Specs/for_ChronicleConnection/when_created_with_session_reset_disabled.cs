// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using Cratis.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection;

public class when_created_with_session_reset_disabled : Specification
{
    readonly ManualTimeProvider _clock = new();
    readonly ConnectionLifecycle _lifecycle = new(NullLogger<ConnectionLifecycle>.Instance);
    ILogger<ChronicleConnection> _logger;
    ConstructorInfo? _publicConstructor;
    ChronicleConnection _connection;

    void Establish()
    {
        _logger = Substitute.For<ILogger<ChronicleConnection>>();
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);

        // The settings ChronicleClient passes must be reachable for a connection registered by the application.
        _publicConstructor = typeof(ChronicleConnection).GetConstructor(
        [
            typeof(ChronicleConnectionString),
            typeof(int),
            typeof(int?),
            typeof(int?),
            typeof(IConnectionLifecycle),
            typeof(ITaskFactory),
            typeof(ICorrelationIdAccessor),
            typeof(ILoggerFactory),
            typeof(CancellationToken),
            typeof(ILogger<ChronicleConnection>),
            typeof(bool),
            typeof(string),
            typeof(string),
            typeof(ITokenProvider),
            typeof(bool),
            typeof(bool),
            typeof(IChronicleServerAddressResolver),
            typeof(ILoadBalancerStrategy),
            typeof(TimeProvider),
            typeof(X509Certificate2Collection),
            typeof(SessionResetOptions),
            typeof(TimeSpan?)
        ]);

        _connection = new ChronicleConnection(
            ChronicleConnectionString.Development,
            2,
            null,
            null,
            _lifecycle,
            new Cratis.Tasks.TaskFactory(),
            Substitute.For<ICorrelationIdAccessor>(),
            NullLoggerFactory.Instance,
            CancellationToken.None,
            _logger,
            skipTlsValidation: false,
            certificatePath: null,
            certificatePassword: null,
            tokenProvider: null,
            skipCompatibilityCheck: true,
            skipKeepAlive: true,
            serverAddressResolver: Substitute.For<IChronicleServerAddressResolver>(),
            loadBalancerStrategy: null,
            timeProvider: _clock,
            certificateAuthorities: null,
            sessionResetOptions: new() { ResetOnLastingRefusal = false },
            maximumRefusalGap: TimeSpan.FromMinutes(2));
    }

    void Because()
    {
        for (var report = 0; report < 3; report++)
        {
            _connection.ReportRefusal(_lifecycle.ConnectionId);
            _clock.Advance(TimeSpan.FromMinutes(1));
        }
        _connection.ReportRefusal(_lifecycle.ConnectionId);
    }

    void Destroy() => _connection.Dispose();

    [Fact] void should_be_constructible_through_the_public_api() => _publicConstructor.ShouldNotBeNull();
    [Fact] void should_report_the_lasting_refusal() => LogsWith("ReportCount").Count().ShouldEqual(1);
    [Fact] void should_not_request_a_session_reset() => LogsWith("Reason").ShouldBeEmpty();

    IEnumerable<IReadOnlyList<KeyValuePair<string, object>>> LogsWith(string key) =>
        _logger.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(call => call.GetArguments()[2])
            .OfType<IReadOnlyList<KeyValuePair<string, object>>>()
            .Where(state => state.Any(arg => arg.Key == key));
}
