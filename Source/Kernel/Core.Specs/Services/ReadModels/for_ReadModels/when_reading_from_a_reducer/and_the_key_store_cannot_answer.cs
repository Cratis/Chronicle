// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_reading_from_a_reducer;

public class and_the_key_store_cannot_answer : given.a_reducer_over_a_protected_event
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_fail_the_read_before_reducing(bool byKey)
    {
        _keyStoreIsDown = true;

        var error = await Catch.Exception(() => Read(byKey));

        error.ShouldBeOfExactType<ProtectedContentUnavailable>();
        _received.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_fail_the_read_of_the_reduced_state(bool byKey)
    {
        _keyStoreGoesDownAfterReducing = true;

        var error = await Catch.Exception(() => Read(byKey));

        error.ShouldBeOfExactType<EncryptionKeyFenceUnavailable>();
        _result.ShouldBeNull();
    }
}
