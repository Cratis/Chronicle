// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Setup.Serialization.for_KernelSerializers;

public class when_passing_a_batch_result_refused_by_an_erased_key : given.the_kernel_serializers
{
    AppendManyResult _sent;
    AppendManyResult _received;
    AppendManyResult _copied;

    void Establish() => _sent = new AppendManyResult { RefusedByErasedKey = true };

    void Because()
    {
        _received = (AppendManyResult)SendBetweenSilos(typeof(AppendManyResult), _sent)!;
        _copied = (AppendManyResult)PassWithinSilo(typeof(AppendManyResult), _sent)!;
    }

    [Fact] void should_keep_the_refusal_between_silos() => _received.RefusedByErasedKey.ShouldBeTrue();
    [Fact] void should_keep_the_refusal_within_a_silo() => _copied.RefusedByErasedKey.ShouldBeTrue();
}
