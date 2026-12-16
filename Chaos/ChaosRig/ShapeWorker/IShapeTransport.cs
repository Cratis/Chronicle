// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>Opens independent attempts against the worker's kernel endpoints.</summary>
internal interface IShapeTransport
{
    /// <summary>Opens a transport attempt with the same process connection identifier.</summary>
    /// <param name="connectionId">The fixed process connection identifier.</param>
    /// <param name="attempt">The zero-based attempt number, used to rotate endpoints.</param>
    /// <returns>The attempt to operate and retire.</returns>
    IShapeSession Open(string connectionId, int attempt);
}
