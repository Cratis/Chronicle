// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Storage.ExternalServices;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceConverters.when_saving;

public class a_service_with_credentials : for_ExternalServiceSecrets.given.secrets_over_a_certificate
{
    IExternalServiceDefinitionsStorage _storage;
    List<ExternalServiceDefinition> _saved;
    ExternalServiceDefinition _stored;
    Cratis.Arc.Validation.ValidationResult? _result;

    async Task Because()
    {
        _saved = [];
        _storage = Substitute.For<IExternalServiceDefinitionsStorage>();
        _storage.Save(Arg.Do<ExternalServiceDefinition>(_saved.Add)).Returns(Task.CompletedTask);
        _storage.Has(Arg.Any<ExternalServiceId>()).Returns(false);

        _result = await _storage.SavePreservingBlankValues([Http(Basic)], "member", _secrets);
        _stored = _saved.Single();
    }

    [Fact] void should_save() => _result.ShouldBeNull();
    [Fact] void should_store_the_password_encrypted() => ExternalServiceSecrets.IsEncrypted(PasswordOf(_stored)).ShouldBeTrue();
    [Fact] void should_not_store_the_password_in_clear_text() => PasswordOf(_stored).ShouldNotContain(Password);
    [Fact] void should_store_a_sensitive_header_encrypted() => ExternalServiceSecrets.IsEncrypted(HeaderOf(_stored, "X-Api-Key")).ShouldBeTrue();
    [Fact] void should_store_a_sensitive_operation_header_encrypted() => ExternalServiceSecrets.IsEncrypted(OperationHeaderOf(_stored, "X-Operation-Token")).ShouldBeTrue();
}
