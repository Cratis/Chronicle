// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Secrets;
using Cratis.Chronicle.Setup;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cratis.Chronicle.Storage.AzureKeyVault.for_AzureKeyVaultChronicleBuilderExtensions;

public class when_configuring_the_secret_store : Specification
{
    ISecretStore _configured;
    ISecretStore _notConfigured;
    int _registrations;

    void Because()
    {
        _configured = Resolve("azure-key-vault", out _registrations);
        _notConfigured = Resolve("mongodb", out _);

        static ISecretStore Resolve(string type, out int registrations)
        {
            var services = new ServiceCollection();
            var builder = Substitute.For<IChronicleBuilder>();
            builder.Services.Returns(services);
            var options = new ChronicleOptions
            {
                Compliance = new() { Encryption = new() { Storage = new() { Type = type, ConnectionDetails = "https://example.vault.azure.net/" } } }
            };

            services.AddSingleton(Substitute.For<Cratis.Chronicle.Storage.Compliance.IEncryptionKeyFence>());
            services.TryAddSingleton<ISecretStore>(sp => new DefaultSecretStoreMarker());
            builder.WithAzureKeyVaultComplianceStorage(options);
            registrations = services.Count(_ => _.ServiceType == typeof(ISecretStore));
            return services.BuildServiceProvider().GetRequiredService<ISecretStore>();
        }
    }

    [Fact] void should_keep_the_secrets_in_key_vault_when_it_is_configured_for_the_keys() => _configured.ShouldBeOfExactType<AzureKeyVaultSecrets>();
    [Fact] void should_replace_the_default_backend_rather_than_add_another() => _registrations.ShouldEqual(1);
    [Fact] void should_keep_the_default_backend_when_key_vault_is_not_configured() => _notConfigured.ShouldBeOfExactType<DefaultSecretStoreMarker>();

    sealed class DefaultSecretStoreMarker : ISecretStore
    {
        public Task Set(SecretAddress address, string value) => Task.CompletedTask;

        public Task<bool> Remove(SecretAddress address) => Task.FromResult(false);

        public Task<string?> Get(SecretAddress address) => Task.FromResult<string?>(null);

        public Task<IReadOnlyList<SecretEntry>> List(string eventStore) => Task.FromResult<IReadOnlyList<SecretEntry>>([]);
    }
}
