// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.when_releasing_for_update;

[PerFactSpecificationLifecycle] // Each case fails a different read of a different property.
public class and_the_key_store_cannot_answer : given.protected_state_and_a_key_store_that_can_fail
{
    [Theory]
    [InlineData("email", true)]
    [InlineData("email", false)]
    [InlineData("apiKey", true)]
    [InlineData("apiKey", false)]
    [InlineData("license", true)]
    [InlineData("license", false)]
    public async Task should_fail_as_an_unavailable_key_store(string property, bool atTheFence)
    {
        Fail(atTheFence);
        KeepOnly(property);

        var error = await Catch.Exception(ReleaseForUpdate);

        ProtectedContentUnavailable.IsCausedByKeyStore(error).ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_still_release_empty_values_to_a_query(bool atTheFence)
    {
        Fail(atTheFence);

        var released = await Release();

        Json(released).ShouldEqual(Json(Plain(string.Empty, string.Empty, string.Empty)));
    }

    void Fail(bool atTheFence)
    {
        var failure = new IOException("unreachable");
        if (atTheFence) _fenceFailure = failure;
        else _keyReadFailure = failure;
    }

    void KeepOnly(string property)
    {
        var properties = (IDictionary<string, object?>)_state;
        foreach (var other in new[] { "email", "apiKey", "license" }.Where(_ => _ != property))
        {
            properties.Remove(other);
        }
    }
}
