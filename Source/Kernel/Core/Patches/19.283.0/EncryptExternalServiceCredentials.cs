// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Patching;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Patches;

/// <summary>
/// Encrypts the credentials of the external services that were stored as clear text.
/// </summary>
/// <remarks>
/// <para>
/// Before external service credentials were encrypted, the basic password, bearer token, OAuth client secret, database password and
/// the values of sensitive headers were stored as they were registered. This patch encrypts each of them with the encryption
/// certificate ring. A value that already carries a key id is encrypted and is left alone, so running the patch again, or
/// after a service was registered by an upgraded node, changes nothing.
/// </para>
/// <para>
/// With no certificate configured the patch does not stop the kernel from starting: it logs a warning and leaves the values as they
/// are. The kernel reads both forms, so nothing breaks. A patch is recorded once it has run, so the values stay in clear text until a client
/// registers the service again, which encrypts them with the configured certificate; clients register their services every time they
/// connect. The patch never writes a value it could not encrypt.
/// </para>
/// </remarks>
/// <param name="storage"><see cref="IStorage"/> for accessing the external service definitions.</param>
/// <param name="secrets">The <see cref="IExternalServiceSecrets"/> encrypting the credentials.</param>
/// <param name="logger">The logger.</param>
public class EncryptExternalServiceCredentials(
    IStorage storage,
    IExternalServiceSecrets secrets,
    ILogger<EncryptExternalServiceCredentials> logger) : ICanApplyPatch
{
    /// <inheritdoc/>
    public SemanticVersion Version => new(19, 283, 0);

    /// <inheritdoc/>
    public async Task Up()
    {
        var encrypted = 0;
        foreach (var eventStore in await storage.GetEventStores())
        {
            var definitions = storage.GetEventStore(eventStore).ExternalServices;
            foreach (var definition in await definitions.GetAll())
            {
                if (!secrets.HasPlainTextSecrets(definition)) continue;

                try
                {
                    await definitions.Save(secrets.Protect(definition));
                    encrypted++;
                    logger.EncryptedCredentials(eventStore, definition.Name.Value);
                }
                catch (EncryptionCertificateNotConfigured)
                {
                    logger.NoCertificateConfigured();
                    return;
                }
                catch (Exception exception) when (exception is ExternalServiceSecretNotEncryptable or EncryptionCertificateNotInRing)
                {
                    logger.CouldNotEncryptCredentials(eventStore, definition.Name.Value, exception);
                }
            }
        }

        logger.PatchCompleted(encrypted);
    }
}
