// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Core.Specs.Patches.for_EncryptExternalServiceCredentials.when_applying_up;

public class and_no_certificate_is_configured : given.a_store_with_services
{
    Exception _exception;

    protected override IExternalServiceSecrets Secrets
    {
        get
        {
            var encryption = Substitute.For<IEncryption>();
            encryption.Encrypt(Arg.Any<string>()).Returns(_ => throw new EncryptionCertificateNotConfigured());
            return new ExternalServiceSecrets(encryption);
        }
    }

    async Task Because() => _exception = await Catch.Exception(_patch.Up);

    [Fact] void should_not_stop_the_kernel_from_starting() => _exception.ShouldBeNull();
    [Fact] void should_leave_every_value_as_it_is() => _saved.ShouldBeEmpty();
}
