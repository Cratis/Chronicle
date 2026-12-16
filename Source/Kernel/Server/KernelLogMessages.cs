// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Server;

internal static partial class KernelLogMessages
{
    [LoggerMessage(LogLevel.Information, "Chronicle listeners are bound; Orleans silo is starting")]
    internal static partial void ListenerBoundSiloStarting(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Information, "Starting Cratis Chronicle Server - Version {Version}")]
    internal static partial void ServerStarting(this ILogger<Kernel> logger, string version);

    [LoggerMessage(LogLevel.Information, "TLS certificate loaded successfully. Server will use HTTPS")]
    internal static partial void TlsCertificateLoaded(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Information, "Silo and gateway traffic is encrypted and authenticated with the TLS certificate")]
    internal static partial void ClusterTrafficEncrypted(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Warning, "Silo and gateway traffic is not encrypted because no TLS certificate file is configured (Tls:CertificatePath)")]
    internal static partial void ClusterTrafficNotEncrypted(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Warning, "Could not load cluster certificate authorities from '{CertificatePath}': {Error}. Keeping the last successfully loaded bundle, if any")]
    internal static partial void ClusterCertificateAuthoritiesLoadFailed(this ILogger<Kernel> logger, string? certificatePath, string error);

    [LoggerMessage(LogLevel.Information, "Silo and gateway traffic is not encrypted by Chronicle because Clustering:TlsEnabled is false")]
    internal static partial void ClusterTrafficTlsDisabled(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Information, "TLS certificate reloaded from disk. Subject {Subject}, thumbprint {Thumbprint}, valid until {NotAfter}")]
    internal static partial void TlsCertificateReloaded(this ILogger<Kernel> logger, string subject, string thumbprint, DateTimeOffset notAfter);

    [LoggerMessage(LogLevel.Error, "The TLS certificate file could not be read, or changed but could not be loaded. Keeping the current certificate")]
    internal static partial void TlsCertificateReloadFailed(this ILogger<Kernel> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "The TLS certificate expires at {NotAfter}, in {DaysRemaining} days. Subject {Subject}. Renew it")]
    internal static partial void TlsCertificateExpiring(this ILogger<Kernel> logger, string subject, DateTimeOffset notAfter, int daysRemaining);

    [LoggerMessage(LogLevel.Error, "The TLS certificate expired at {NotAfter}. Subject {Subject}. Renew it")]
    internal static partial void TlsCertificateExpired(this ILogger<Kernel> logger, string subject, DateTimeOffset notAfter);

    [LoggerMessage(LogLevel.Error, "The TLS certificate refresh failed unexpectedly. It will be retried")]
    internal static partial void TlsCertificateRefreshFailed(this ILogger<Kernel> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "No TLS certificate configured. Generated a self-signed development certificate (Development mode only)")]
    internal static partial void DevelopmentCertificateGenerated(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Error, "No TLS certificate is configured. The Chronicle port requires a certificate to serve gRPC and HTTP on a single port")]
    internal static partial void TlsCertificateMissingProduction(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Warning, "Port bind conflict at {Endpoint}; current TCP holders: {Holders}")]
    internal static partial void PortBindConflict(this ILogger<Kernel> logger, System.Net.EndPoint endpoint, string holders);

    [LoggerMessage(LogLevel.Debug, "Configuring server to listen on port {Port} for gRPC (HTTP/2) and Workbench, API and OAuth (HTTP/1.1)")]
    internal static partial void ServerListening(this ILogger<Kernel> logger, int port);

    [LoggerMessage(LogLevel.Information, "Exposing the health endpoint on dedicated port {Port} (TLS: {TlsEnabled})")]
    internal static partial void HealthEndpointListening(this ILogger<Kernel> logger, int port, bool tlsEnabled);

    [LoggerMessage(LogLevel.Debug, "Cratis Chronicle Server configured successfully - starting services")]
    internal static partial void ServerConfigured(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Warning, "No encryption certificate is configured. Data Protection keys are stored without certificate protection, and value encryption has no certificate to use")]
    internal static partial void EncryptionCertificateRingNotConfigured(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Information, "Encryption-certificate ring loaded with {CertificateCount} certificate(s), active key id {ActiveKeyId}")]
    internal static partial void EncryptionCertificateRingLoaded(this ILogger<Kernel> logger, int certificateCount, string activeKeyId);

    [LoggerMessage(LogLevel.Information, "Encryption certificate {KeyId} is {Role} - subject '{Subject}', valid until {NotAfter}, loaded from '{CertificatePath}'")]
    internal static partial void EncryptionCertificateInRing(this ILogger<Kernel> logger, string keyId, EncryptionCertificateRole role, string subject, DateTimeOffset notAfter, string certificatePath);

    [LoggerMessage(LogLevel.Warning, "Encryption certificate {KeyId} expired on {NotAfter}. It still decrypts what it protected, but it cannot be the active certificate")]
    internal static partial void EncryptionCertificateInRingHasExpired(this ILogger<Kernel> logger, string keyId, DateTimeOffset notAfter);

    [LoggerMessage(LogLevel.Information, "Cratis Chronicle Server started successfully - ready and listening on port {Port} for gRPC (HTTP/2) and Workbench, API and OAuth (HTTP/1.1)")]
    internal static partial void ServerStarted(this ILogger<Kernel> logger, int port);

    [LoggerMessage(LogLevel.Information, "Shutdown signal received. Chronicle Server is shutting down...")]
    internal static partial void ServerShuttingDown(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Information, "Shutdown was requested while the server was still starting. Stopping gracefully instead of continuing to bind")]
    internal static partial void ServerShutdownDuringStartup(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Information, "Chronicle Server stopped. Exiting with code {ExitCode}")]
    internal static partial void ServerStopped(this ILogger<Kernel> logger, int exitCode);

    [LoggerMessage(LogLevel.Warning, "Chronicle Server stopped. Exiting with code {ExitCode}, which the server requested")]
    internal static partial void ServerStoppedWithRequestedExitCode(this ILogger<Kernel> logger, int exitCode);

    [LoggerMessage(LogLevel.Critical, "Chronicle Server did not stop within the host shutdown timeout of {ShutdownTimeout}; the stop took {StopDuration}. Exiting with code {ExitCode}")]
    internal static partial void ServerStopTimedOut(this ILogger<Kernel> logger, Exception? exception, TimeSpan shutdownTimeout, TimeSpan stopDuration, int exitCode);

    [LoggerMessage(LogLevel.Critical, "Chronicle Server failed while stopping. Exiting with code {ExitCode}")]
    internal static partial void ServerStopFailed(this ILogger<Kernel> logger, Exception? exception, int exitCode);

    [LoggerMessage(LogLevel.Critical, "Chronicle Server stopped, but releasing its services afterwards failed. Exiting with code {ExitCode}")]
    internal static partial void ServerDisposeFailed(this ILogger<Kernel> logger, Exception? exception, int exitCode);

    [LoggerMessage(LogLevel.Warning, "The Workbench feature is enabled but the Workbench UI was not found - it is neither embedded in this build nor present in the web root '{WebRoot}' - the server runs without serving the Workbench UI")]
    internal static partial void WorkbenchUINotAvailable(this ILogger<Kernel> logger, string webRoot);

    [LoggerMessage(LogLevel.Warning, "Localhost clustering is configured while storage points at a non-local host and the single-writer lease is disabled. Another node sharing this storage can silently process the same data. Enable Clustering.SingleWriterLease, or use MongoDB clustering on every node with MongoDB storage for them to join as one cluster")]
    internal static partial void LocalhostClusteringAgainstSharedStorage(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Warning, "Clustering.SingleWriterLease.Standby is set, but this kernel does not use the single-writer lease (it applies to Localhost clustering on persistent storage), so standby has no effect.")]
    internal static partial void StandbyWithoutSingleWriterLease(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Warning, "The experimental Orleans distributed grain directory is enabled (Clustering.DistributedGrainDirectoryEnabled). Every node in the cluster must use the same setting; change it only by stopping and starting the whole cluster, never in a rolling upgrade")]
    internal static partial void DistributedGrainDirectoryEnabled(this ILogger<Kernel> logger);

    [LoggerMessage(LogLevel.Critical, "Unhandled exception occurred (terminating: {IsTerminating})")]
    internal static partial void UnhandledException(this ILogger<Kernel> logger, Exception exception, bool isTerminating);

    [LoggerMessage(LogLevel.Error, "Unobserved task exception occurred; owner: {Owner}")]
    internal static partial void UnobservedTaskException(this ILogger<Kernel> logger, Exception exception, string owner);

    [LoggerMessage(LogLevel.Warning, "Unobserved transient task exception occurred and was ignored; owner: {Owner}")]
    internal static partial void UnobservedTransientTaskException(this ILogger<Kernel> logger, Exception exception, string owner);

    [LoggerMessage("{Suppressed} more unobserved {Exception} task exceptions were counted but not written; owner: {Owner}. The first for each owner in each {Seconds} second window is written in full")]
    internal static partial void UnobservedTaskExceptionsSuppressed(this ILogger<Kernel> logger, LogLevel level, int suppressed, string exception, string owner, int seconds);
}
