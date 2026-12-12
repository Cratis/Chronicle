// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;

namespace Cratis.Chronicle.Server.for_SchemaCommandCancellation;

public class when_a_stop_signal_arrives : Specification
{
    SchemaCommandCancellation _cancellation;
    PosixSignalContext _context;

    void Establish()
    {
        _cancellation = SchemaCommandCancellation.Unregistered();
        _context = new PosixSignalContext(PosixSignal.SIGTERM);
    }

    void Because() => _cancellation.OnSignal(_context);

    [Fact] void should_cancel_the_schema_action() => _cancellation.Token.IsCancellationRequested.ShouldBeTrue();
    [Fact] void should_suppress_immediate_termination_so_the_action_can_end_and_log() => _context.Cancel.ShouldBeTrue();

    void Destroy() => _cancellation.Dispose();
}
