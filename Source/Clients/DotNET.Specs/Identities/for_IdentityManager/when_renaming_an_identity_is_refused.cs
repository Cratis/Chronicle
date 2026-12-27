// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Identities;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Identities.for_IdentityManager;

public class when_renaming_an_identity_is_refused : given.an_identity_manager
{
    const string Reason = "The identity cannot be renamed.";
    Exception _error;

    void Establish() => _identities.RenameIdentity(Arg.Any<RenameIdentityRequest>(), Arg.Any<CallContext>())
        .Returns(new CommandResult { ExceptionMessages = [Reason] });

    async Task Because() => _error = await Catch.Exception(() => _manager.Rename("person-42", "The New Name"));

    [Fact] void should_report_the_command_failure() => _error.ShouldBeOfExactType<CommandFailed>();
    [Fact] void should_preserve_the_kernel_reason() => _error.Message.ShouldContain(Reason);
}
