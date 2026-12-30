// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Secrets;
using Cratis.Chronicle.Setup;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cratis.Chronicle.Storage.Vault.for_VaultChronicleBuilderExtensions;

public class when_configuring_the_secret_store : Specification
{
    string _previousToken;
    ISecretStore _vaultConfigured;
    ISecretStore _notConfigured;
    int _registrations;

    void Establish()
    {
        _previousToken = Environment.GetEnvironmentVariable("VAULT_TOKEN");
        Environment.SetEnvironmentVariable("VAULT_TOKEN", "a-token-that-is-never-used");
    }

    void Because()
    {
        _vaultConfigured = Resolve("vault", registerDefaultFirst: true, out _registrations);
        _notConfigured = Resolve("mongodb", registerDefaultFirst: true, out _);

        static ISecretStore Resolve(string type, bool registerDefaultFirst, out int registrations)
        {
            var services = new ServiceCollection();
            var builder = Substitute.For<IChronicleBuilder>();
            builder.Services.Returns(services);
            var options = new ChronicleOptions
            {
                Compliance = new() { Encryption = new() { Storage = new() { Type = type, ConnectionDetails = "http://localhost:8200" } } }
            };

            if (registerDefaultFirst)
            {
                services.TryAddSingleton<ISecretStore>(sp => new DefaultSecretStoreMarker());
            }

            builder.WithVaultComplianceStorage(options);
            registrations = services.Count(_ => _.ServiceType == typeof(ISecretStore));
            return services.BuildServiceProvider().GetRequiredService<ISecretStore>();
        }
    }

    void Destroy() => Environment.SetEnvironmentVariable("VAULT_TOKEN", _previousToken);

    [Fact] void should_keep_the_secrets_in_vault_when_vault_is_configured_for_the_keys() => _vaultConfigured.ShouldBeOfExactType<VaultSecrets>();
    [Fact] void should_replace_the_default_backend_rather_than_add_another() => _registrations.ShouldEqual(1);
    [Fact] void should_keep_the_default_backend_when_vault_is_not_configured() => _notConfigured.ShouldBeOfExactType<DefaultSecretStoreMarker>();

    sealed class DefaultSecretStoreMarker : ISecretStore
    {
        public Task Set(SecretAddress address, string value) => Task.CompletedTask;

        public Task<bool> Remove(SecretAddress address) => Task.FromResult(false);

        public Task<string?> Get(SecretAddress address) => Task.FromResult<string?>(null);

        public Task<IReadOnlyList<SecretEntry>> List(string eventStore) => Task.FromResult<IReadOnlyList<SecretEntry>>([]);
    }
}
