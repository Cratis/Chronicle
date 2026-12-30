// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Patches;

internal static partial class EncryptExternalServiceCredentialsLogging
{
    [LoggerMessage(LogLevel.Information, "Encrypted the credentials of external service {Service} in event store {EventStore}")]
    internal static partial void EncryptedCredentials(this ILogger<EncryptExternalServiceCredentials> logger, EventStoreName eventStore, string service);

    [LoggerMessage(LogLevel.Warning, "No encryption certificate is configured, so the credentials of external services stay stored as clear text. Configure one; the kernel reads both forms, and a service is encrypted the next time it is registered")]
    internal static partial void NoCertificateConfigured(this ILogger<EncryptExternalServiceCredentials> logger);

    [LoggerMessage(LogLevel.Warning, "The credentials of external service {Service} in event store {EventStore} could not be encrypted and stay as they are")]
    internal static partial void CouldNotEncryptCredentials(this ILogger<EncryptExternalServiceCredentials> logger, EventStoreName eventStore, string service, Exception exception);

    [LoggerMessage(LogLevel.Information, "Encrypted the credentials of {Count} external services")]
    internal static partial void PatchCompleted(this ILogger<EncryptExternalServiceCredentials> logger, int count);
}
