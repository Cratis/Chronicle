// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.given;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.when_creating;

public class an_equivalent_application : an_existing_application
{
    async Task Because() => await _storage.Create(_original with
    {
        Permissions = ["ept:token"],
        Properties = Settings("""{"level":1,"enabled":true}"""),
    });

    [Fact] async Task should_leave_one_application() => (await _storage.Count()).ShouldEqual(1L);

    [Fact] async Task should_keep_the_original_values()
    {
        var application = (await _storage.GetAll()).Single();
        application.Id.ShouldEqual(_original.Id);
        application.Permissions.ShouldContainOnly(_original.Permissions);
        JsonElement.DeepEquals(application.Properties["settings"], _original.Properties["settings"]).ShouldBeTrue();
    }
}
