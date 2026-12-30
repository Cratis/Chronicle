// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Core.Specs.Patches.for_EncryptExternalServiceCredentials.when_applying_up;

public class and_a_second_run_finds_them_encrypted : given.a_store_with_services
{
    async Task Because()
    {
        await _patch.Up();
        var encrypted = _saved.Single();
        _saved.Clear();
        _definitions.GetAll().Returns(Task.FromResult<IEnumerable<ExternalServiceDefinition>>([encrypted, _alreadyEncrypted, _withoutCredentials]));
        await _patch.Up();
    }

    [Fact] void should_not_write_anything_the_second_time() => _saved.ShouldBeEmpty();
}
