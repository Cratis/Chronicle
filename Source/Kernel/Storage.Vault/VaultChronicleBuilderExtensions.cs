// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Secrets;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Setup;

/// <summary>
/// Extension methods for <see cref="IChronicleBuilder"/> for configuring Chronicle to use HashiCorp Vault for compliance storage.
/// </summary>
public static class VaultChronicleBuilderExtensions
{
    /// <summary>
    /// Configures Chronicle to use HashiCorp Vault for encryption key storage, based on the <see cref="ChronicleOptions"/>.
    /// </summary>
    /// <remarks>
    /// When <see cref="Encryption.Storage"/> is configured and its type is <c language="csharp">vault</c>,
    /// this method adds a <see cref="Storage.Vault.VaultEncryptionKeyStorage"/> wrapped in a <see cref="CacheEncryptionKeyStorage"/>
    /// as <see cref="IEncryptionKeyStorage"/>, taking over from the default storage registration.
    /// With <see cref="Encryption.MigrateFromDefaultStorage"/> set it becomes the primary of a composite over the
    /// default storage instead, so keys that only exist there keep being served and are moved into Vault as they
    /// are read.
    /// The same vault also holds the secrets clients store for the kernel to use (<see cref="ISecretStore"/>), replacing the default database backend.
    /// If compliance encryption storage is not configured, or the type is not <c language="csharp">vault</c>, no changes are made.
    /// </remarks>
    /// <param name="builder"><see cref="IChronicleBuilder"/> to configure.</param>
    /// <param name="options"><see cref="ChronicleOptions"/> to use.</param>
    /// <returns><see cref="IChronicleBuilder"/> for continuation.</returns>
    public static IChronicleBuilder WithVaultComplianceStorage(this IChronicleBuilder builder, ChronicleOptions options)
    {
        var complianceStorage = options.Compliance.Encryption.Storage;

        if (complianceStorage is null ||
            !string.Equals(complianceStorage.Type, Storage.Vault.StorageType.Vault, StringComparison.OrdinalIgnoreCase))
        {
            return builder;
        }

        builder.Services.AddSingleton<IEncryptionKeyStoreUpgradeCheck>(_ =>
            new Storage.Vault.VaultKeyStoreUpgradeCheck(Storage.Vault.VaultClients.Create(complianceStorage.ConnectionDetails)));
        builder.Services.AddSingleton<IEncryptionKeyStoreMigrator>(serviceProvider =>
            new Storage.Vault.VaultKeyStoreMigrator(
                Storage.Vault.VaultClients.Create(complianceStorage.ConnectionDetails),
                logger: serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger<Storage.Vault.VaultKeyStoreMigrator>()));

        builder.Services.Replace(ServiceDescriptor.Singleton<ISecretStore>(serviceProvider => new Storage.Vault.VaultSecrets(
            new Storage.Vault.VaultSecretStore(Storage.Vault.VaultClients.Create(complianceStorage.ConnectionDetails)),
            serviceProvider.GetService<TimeProvider>() ?? TimeProvider.System)));

        return builder.WithComplianceEncryptionKeyStorage(
            options,
            serviceProvider => new CacheEncryptionKeyStorage(
                new Storage.Vault.VaultEncryptionKeyStorage(
                    complianceStorage.ConnectionDetails,
                    logger: serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger<Storage.Vault.VaultEncryptionKeyStorage>())));
    }
}
