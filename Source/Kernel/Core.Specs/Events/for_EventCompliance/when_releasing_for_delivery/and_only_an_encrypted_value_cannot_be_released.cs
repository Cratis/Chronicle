// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_for_delivery;

public class and_only_an_encrypted_value_cannot_be_released : given.an_event_for_delivery
{
    void Establish()
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)["secret"] = ((IDictionary<string, object?>)_event.Content)["secret"];
        _event = _event with { Content = content, GenerationalContent = new Dictionary<int, string>() };
        _keys.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .ThrowsAsync(new IOException("unreachable"));
    }

    async Task Because() => _error = await Catch.Exception(ReleaseForDelivery);

    [Fact] void should_hold_the_delivery() => _error.ShouldBeOfExactType<ProtectedContentUnavailable>();
}
