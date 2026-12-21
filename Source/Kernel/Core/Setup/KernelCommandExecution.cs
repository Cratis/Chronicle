// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Chronicle.Setup;

/// <summary>
/// Marks the asynchronous flow in which the kernel executes one of its own commands through the Arc command pipeline.
/// </summary>
/// <remarks>
/// A kernel hosted in-process shares its host - and that host's Arc type discovery - with an application. The marker
/// lets <see cref="KernelSideInstancesOf{T}"/> tell the kernel's own command executions apart from the application's,
/// so the kernel's commands see only the extension points a stand-alone kernel host would discover, while the
/// application's commands keep seeing everything.
/// </remarks>
internal static class KernelCommandExecution
{
    static readonly AsyncLocal<Scope?> _active = new();

    /// <summary>
    /// Gets a value indicating whether the current asynchronous flow is executing a kernel command.
    /// </summary>
    internal static bool IsActive => _active.Value is not null;

    /// <summary>
    /// Marks the current asynchronous flow as executing a kernel command until the returned scope is disposed.
    /// </summary>
    /// <param name="reportFailure">Optional callback for a failure caught by the command pipeline.</param>
    /// <returns>An <see cref="IDisposable"/> that restores the previous state when disposed.</returns>
    internal static IDisposable Begin(Action<CommandContext, Exception, IReadOnlyList<string>>? reportFailure = null)
    {
        var scope = new Scope(_active.Value, reportFailure);
        _active.Value = scope;
        return scope;
    }

    /// <summary>Reports a failure before the pipeline converts it to a result.</summary>
    /// <param name="context">The command execution.</param>
    /// <param name="exception">The original exception.</param>
    /// <param name="codes">Any public codes mapped from the failure.</param>
    internal static void ReportFailure(CommandContext context, Exception exception, IReadOnlyList<string> codes) => _active.Value?.ReportFailure?.Invoke(context, exception, codes);

    sealed class Scope(Scope? previous, Action<CommandContext, Exception, IReadOnlyList<string>>? reportFailure) : IDisposable
    {
        internal Action<CommandContext, Exception, IReadOnlyList<string>>? ReportFailure { get; } = reportFailure;

        public void Dispose() => _active.Value = previous;
    }
}
