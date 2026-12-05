// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Clients;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections;

internal static partial class ChronicleConnectionLogMessages
{
    /// <summary>
    /// Logs that a connection is being established.
    /// </summary>
    /// <param name="logger"><see cref="ILogger"/> to log to.</param>
    /// <param name="redactedConnectionString">The connection string with its credentials masked - <see cref="ChronicleConnectionString.Redacted"/>, never <see cref="ChronicleConnectionString.ToString"/>.</param>
    [LoggerMessage(LogLevel.Information, "Connecting to Chronicle ({RedactedConnectionString})")]
    internal static partial void Connecting(this ILogger<ChronicleConnection> logger, string redactedConnectionString);

    [LoggerMessage(LogLevel.Information, "Configuring Chronicle connection with connection string: {RedactedConnectionString}")]
    internal static partial void Configuring(this ILogger<ChronicleConnection> logger, string redactedConnectionString);

    [LoggerMessage(LogLevel.Information, "Connected to Chronicle")]
    internal static partial void Connected(this ILogger<ChronicleConnection> logger);

    [LoggerMessage(LogLevel.Information, "Disconnected from Chronicle")]
    internal static partial void Disconnected(this ILogger<ChronicleConnection> logger);

    [LoggerMessage(LogLevel.Error, "No Chronicle server accepted a connection within {TimeoutSeconds} seconds. Candidates: {Servers}")]
    internal static partial void TimedOut(this ILogger<ChronicleConnection> logger, string servers, int timeoutSeconds);

    [LoggerMessage(LogLevel.Warning, "Could not complete the handshake with Chronicle server {Server}: {Reason}")]
    internal static partial void EndpointHandshakeFailed(this ILogger<ChronicleConnection> logger, string server, string reason);

    [LoggerMessage(LogLevel.Warning, "The keep-alive stream from Chronicle server {Server} ended, reconnecting")]
    internal static partial void KeepAliveStreamEnded(this ILogger<ChronicleConnection> logger, string server);

    [LoggerMessage(LogLevel.Warning, "Could not answer a keep-alive from Chronicle")]
    internal static partial void KeepAliveAnswerFailed(this ILogger<ChronicleConnection> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Chronicle reports that it is {Status}: calls to it may be slow or time out until it recovers")]
    internal static partial void KernelIsBusy(this ILogger<ChronicleConnection> logger, KernelStatus status);

    [LoggerMessage(LogLevel.Information, "Chronicle reports that it is accepting calls normally again")]
    internal static partial void KernelIsAccepting(this ILogger<ChronicleConnection> logger);

    [LoggerMessage(LogLevel.Warning, "No Chronicle server accepted a connection within {TimeoutSeconds} seconds. Candidates: {Server} - retrying in the background")]
    internal static partial void NotAcceptingConnectionsYet(this ILogger<ChronicleConnection> logger, string server, int timeoutSeconds);

    [LoggerMessage(LogLevel.Warning, "Could not resolve the Chronicle servers for {ConnectionString}: {Reason} - retrying in the background. The servers may not be published yet, or the name may be misspelled")]
    internal static partial void CouldNotResolveServers(this ILogger<ChronicleConnection> logger, string connectionString, string reason);

    [LoggerMessage(LogLevel.Error, "Still could not resolve the Chronicle servers for {ConnectionString} after {Attempts} attempts in a row: {Reason} - check that the name in the connection string is spelled correctly; retrying in the background")]
    internal static partial void StillCouldNotResolveServers(this ILogger<ChronicleConnection> logger, string connectionString, int attempts, string reason);

    [LoggerMessage(LogLevel.Warning, "Server certificate validation is disabled for {Servers}; any certificate is accepted. Set skipTlsValidation=false once the server certificate is trusted.")]
    internal static partial void ServerCertificateValidationDisabled(this ILogger<ChronicleConnection> logger, string servers);

    [LoggerMessage(LogLevel.Debug, "Using client certificate from {Path}")]
    internal static partial void UsingClientCertificate(this ILogger<ChronicleConnection> logger, string path);

    [LoggerMessage(LogLevel.Information, "Attempting Chronicle server {Server}")]
    internal static partial void AttemptingEndpoint(this ILogger<ChronicleConnection> logger, string server);

    [LoggerMessage(LogLevel.Warning, "Gave up waiting {TimeoutSeconds} seconds for the connect attempt already in progress ({Attempt}); no new endpoint was attempted by this caller")]
    internal static partial void WaitingForConnectAttemptTimedOut(this ILogger<ChronicleConnection> logger, string attempt, int timeoutSeconds);

    [LoggerMessage(LogLevel.Warning, "The connected handlers have not finished after {TimeoutSeconds} seconds ({Attempt}); the connect lock is released and they keep running in the background")]
    internal static partial void ConnectedHandlersStillRunning(this ILogger<ChronicleConnection> logger, string attempt, int timeoutSeconds);

    [LoggerMessage(LogLevel.Error, "The connect attempt in progress ({Attempt}) has held the connect lock for {ElapsedSeconds} seconds and is abandoned: the channel is torn down and the next attempt starts from a fresh connect lock")]
    internal static partial void AbandonedStuckConnectAttempt(this ILogger<ChronicleConnection> logger, string attempt, int elapsedSeconds);

    [LoggerMessage(LogLevel.Debug, "Grpc channel created for address {Address}")]
    internal static partial void ChannelCreated(this ILogger<ChronicleConnection> logger, string address);

    [LoggerMessage(LogLevel.Warning, "Lasting connection refusal on Chronicle connection {ConnectionId}: {ReportCount} reports")]
    internal static partial void LastingConnectionRefusal(this ILogger<ChronicleConnection> logger, ConnectionId connectionId, long reportCount);

    [LoggerMessage("Chronicle session reset requested for connection {ConnectionId}: {Reason}; next observer-reported reset allowed after {Interval}")]
    internal static partial void SessionResetRequested(this ILogger<ChronicleConnection> logger, LogLevel level, ConnectionId connectionId, string reason, TimeSpan interval);

    [LoggerMessage(LogLevel.Information, "Chronicle session reset held back for connection {ConnectionId}: {Reason}; waiting {Remaining}")]
    internal static partial void SessionResetHeldBack(this ILogger<ChronicleConnection> logger, ConnectionId connectionId, string reason, TimeSpan remaining);

    [LoggerMessage(LogLevel.Information, "Chronicle server {Server} refused the handshake ({Status}); refreshing the access token before the next attempt")]
    internal static partial void RefreshingTokenAfterRefusedHandshake(this ILogger<ChronicleConnection> logger, string server, string status);

    [LoggerMessage(LogLevel.Warning, "Could not refresh the access token after a refused handshake: {Reason}")]
    internal static partial void TokenRefreshAfterRefusedHandshakeFailed(this ILogger<ChronicleConnection> logger, string reason);
}
