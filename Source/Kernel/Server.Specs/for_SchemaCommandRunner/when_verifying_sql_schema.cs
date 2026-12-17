// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Sql.Schema;

namespace Cratis.Chronicle.Server.for_SchemaCommandRunner;

public class when_verifying_sql_schema : Specification
{
    readonly CancellationTokenSource _cancellation = new();
    ISchemaProvisioner _provisioner;
    SchemaCommand _command;
    Exception? _error;

    void Establish()
    {
        _command = SchemaCommand.Parse(["--verify-schema", "--event-store", "orders", "--namespace", "tenant"]);
        _provisioner = Substitute.For<ISchemaProvisioner>();
        _provisioner.Verify(_command.Scope, _cancellation.Token).Returns(async call =>
        {
            await _cancellation.CancelAsync();
            call.Arg<CancellationToken>().ThrowIfCancellationRequested();
            return new SchemaReport([]);
        });
    }

    async Task Because() => _error = await Catch.Exception(() => SchemaCommandRunner.RunSqlAction(_provisioner, _command, SchemaAction.VerifyAndExit, _cancellation.Token));

    [Fact] void should_stop_with_the_runner_cancellation() => _error.ShouldBeAssignableFrom<OperationCanceledException>();
    [Fact] void should_pass_the_runner_token_to_verify() => _provisioner.Received(1).Verify(_command.Scope, _cancellation.Token);
    [Fact] void should_never_migrate_during_verify() => _provisioner.DidNotReceive().Migrate(Arg.Any<SchemaScope>(), Arg.Any<CancellationToken>());

    void Destroy() => _cancellation.Dispose();
}
