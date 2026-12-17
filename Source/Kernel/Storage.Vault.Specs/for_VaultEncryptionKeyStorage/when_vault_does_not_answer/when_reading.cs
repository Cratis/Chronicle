// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using VaultSharp;
using VaultSharp.V1.Commons;

namespace Cratis.Chronicle.Storage.Vault.for_VaultEncryptionKeyStorage.when_vault_does_not_answer;

public class when_reading : Specification
{
    const string Identifier = "marker-identifier";
    static readonly TimeSpan _budget = TimeSpan.FromMilliseconds(200);

    List<string> _notFailed = [];
    List<string> _wrongError = [];
    List<string> _leaking = [];
    TimeSpan _longest;

    async Task Because()
    {
        var client = Substitute.For<IVaultClient>();
        var engine = client.V1.Secrets.KeyValue.V2;
        engine.ReadSecretAsync(Arg.Any<string>(), Arg.Any<int?>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(_ => new TaskCompletionSource<Secret<SecretData>>().Task);
        engine.ReadSecretPathsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(_ => new TaskCompletionSource<Secret<ListInfo>>().Task);
        var storage = new VaultEncryptionKeyStorage(client, readBudget: _budget);

        var reads = new (string Name, Func<Task> Read)[]
        {
            ("latest", () => storage.TryGetLatestFor("store", "ns", Identifier)),
            ("try get", () => storage.TryGetFor("store", "ns", Identifier)),
            ("get", () => storage.GetFor("store", "ns", Identifier)),
            ("has", () => storage.HasFor("store", "ns", Identifier)),
            ("has revision", () => storage.HasFor("store", "ns", Identifier, 1)),
            ("key state", () => storage.HasKeyStateFor("store", "ns", Identifier)),
            ("erasure", () => storage.GetErasureFor("store", "ns", Identifier))
        };

        foreach (var (name, read) in reads)
        {
            var watch = Stopwatch.StartNew();
            var error = await Catch.Exception(read);
            _longest = watch.Elapsed > _longest ? watch.Elapsed : _longest;
            if (error is null)
            {
                _notFailed.Add(name);
            }
            else if (error is not VaultOperationBudgetExceeded)
            {
                _wrongError.Add(name);
            }
            else if (error.Message.Contains(Identifier) || error.Message.Contains("store") || error.Message.Contains("ns"))
            {
                _leaking.Add(name);
            }
        }
    }

    [Fact] void should_fail_every_read() => _notFailed.ShouldBeEmpty();
    [Fact] void should_fail_with_the_budget_error_rather_than_an_absent_result() => _wrongError.ShouldBeEmpty();
    [Fact] void should_not_name_the_key_or_its_location() => _leaking.ShouldBeEmpty();
    [Fact] void should_fail_within_a_few_budgets() => _longest.ShouldBeLessThan(_budget * 20);
}
