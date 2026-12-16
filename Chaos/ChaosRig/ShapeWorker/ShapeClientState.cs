// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>Process and session evidence, captured together.</summary>
/// <param name="Generation">The worker process generation.</param>
/// <param name="ConnectionId">The process's fixed connection identifier.</param>
/// <param name="Applied">The number of sessions whose waves finished sending.</param>
/// <param name="Lost">The number of applied sessions subsequently lost.</param>
/// <param name="Ready">Whether a fully applied session can currently do work.</param>
internal sealed record ShapeClientState(Guid Generation, string ConnectionId, int Applied, int Lost, bool Ready);
