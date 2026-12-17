// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.for_SchemaProvisioner;

public class when_verifying_with_a_cancelled_token : given.a_schema_provisioner
{
    Exception? _error;

    async Task Establish() => await _provisioner.Migrate(Scope);

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        _error = await Catch.Exception(() => _provisioner.Verify(Scope, cancellation.Token));
    }

    [Fact] void should_stop_with_cancellation() => _error.ShouldBeAssignableFrom<OperationCanceledException>();
}
