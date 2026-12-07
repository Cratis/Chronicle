// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Registrations;

/// <summary>
/// One attempt at registering all artifacts on a connection.
/// </summary>
/// <param name="Progress">The <see cref="RegistrationProgress"/> of the connection the attempt runs on.</param>
/// <param name="Attempt">The startup attempt the stages report their progress to.</param>
internal sealed record RegistrationPass(RegistrationProgress Progress, (long Epoch, long? Id) Attempt);
