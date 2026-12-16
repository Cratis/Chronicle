// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics;

/// <summary>
/// Carries the calling grain interface for storage diagnostics.
/// </summary>
/// <remarks>
/// The value flows across awaits and is restored when the call exits. Work that captures the execution context
/// during a call can retain the attribution after it exits. Work started with execution context flow suppressed
/// reads <see cref="None"/> unless it enters its own scope. The value is for log attribution only.
/// </remarks>
internal static class CallingGrain
{
    /// <summary>Attribution when there is no calling grain in the current context.</summary>
    internal const string None = "none";

    static readonly AsyncLocal<string?> _current = new();

    /// <summary>Gets the calling grain interface in the current execution context.</summary>
    internal static string Current => _current.Value ?? None;

    /// <summary>Sets the calling grain interface until the scope is disposed.</summary>
    /// <param name="grainType">The interface name of the calling grain.</param>
    /// <returns>The scope that restores the previous value.</returns>
    internal static Scope Enter(string grainType)
    {
        var previous = _current.Value;
        _current.Value = grainType;
        return new(previous);
    }

    /// <summary>Restores the previous calling grain when the scope exits.</summary>
    /// <param name="previous">The previous ambient value.</param>
    internal readonly struct Scope(string? previous) : IDisposable
    {
        /// <inheritdoc/>
        public void Dispose() => _current.Value = previous;
    }
}
