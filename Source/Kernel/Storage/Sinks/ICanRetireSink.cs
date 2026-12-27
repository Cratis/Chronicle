// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Optional sink capability for being taken out of use when a sink for a newer read model definition replaces it.
/// </summary>
public interface ICanRetireSink
{
    /// <summary>
    /// Retires the sink unless it has an open window. A retired sink refuses later writes and later windows
    /// with <see cref="SinkWasReplaced"/>, before anything is written.
    /// </summary>
    /// <returns>True if the sink was retired, false if it has an open window.</returns>
    bool TryRetire();
}
