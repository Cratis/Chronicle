// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.when_creating;

public class a_different_application_with_the_same_id : an_existing_application
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _storage.Create(_original with
    {
        Properties = Settings("""{"enabled":false,"level":1}"""),
    }));

    [Fact] void should_fail_to_create_the_conflicting_application() => _error.ShouldBeOfExactType<DbUpdateException>();

    [Fact] async Task should_keep_only_the_original_application()
    {
        var application = (await _storage.GetAll()).Single();
        application.Id.ShouldEqual(_original.Id);
        JsonElement.DeepEquals(application.Properties["settings"], _original.Properties["settings"]).ShouldBeTrue();
    }
}
