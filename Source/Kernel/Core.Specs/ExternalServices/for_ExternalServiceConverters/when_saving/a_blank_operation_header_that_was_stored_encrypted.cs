// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Storage.ExternalServices;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceConverters.when_saving;

public class a_blank_operation_header_that_was_stored_encrypted : for_ExternalServiceSecrets.given.secrets_over_a_certificate
{
    List<ExternalServiceDefinition> _saved;
    ExternalServiceDefinition _previous;

    async Task Because()
    {
        _previous = _secrets.Protect(Http(Basic));
        _saved = [];
        var storage = Substitute.For<IExternalServiceDefinitionsStorage>();
        storage.Save(Arg.Do<ExternalServiceDefinition>(_saved.Add)).Returns(Task.CompletedTask);
        storage.Has(Arg.Any<ExternalServiceId>()).Returns(true);
        storage.Get(Arg.Any<ExternalServiceId>()).Returns(_previous);

        var blank = Http(Basic);
        var put = blank.Endpoint.Writes!.Operations["Put"];
        blank = blank with
        {
            Endpoint = blank.Endpoint with
            {
                Writes = blank.Endpoint.Writes with
                {
                    Operations = new Dictionary<string, ExternalServiceOperation>
                    {
                        ["Put"] = put with { Headers = new Dictionary<string, string> { ["X-Operation-Token"] = string.Empty, ["X-Tenant"] = "acme" } }
                    }
                }
            }
        };
        await storage.SavePreservingBlankValues([blank], "member", _secrets);
    }

    [Fact] void should_keep_the_stored_encrypted_value() => OperationHeaderOf(_saved.Single(), "X-Operation-Token").ShouldEqual(OperationHeaderOf(_previous, "X-Operation-Token"));
    [Fact] void should_still_decrypt_it() => OperationHeaderOf(_secrets.RevealOperations(_saved.Single()), "X-Operation-Token").ShouldEqual(OperationApiKey);
}
