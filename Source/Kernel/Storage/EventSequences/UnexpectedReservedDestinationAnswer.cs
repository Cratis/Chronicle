// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.EventSequences;

/// <summary>
/// Exception that gets thrown when the storage provider answers which built-in event sequence an identifier resolves to with something that cannot be interpreted.
/// </summary>
/// <param name="answer">A description of the answer, never the identifier's content.</param>
public class UnexpectedReservedDestinationAnswer(string answer) : Exception($"The storage provider gave an unexpected answer when resolving the destination of an event sequence: {answer}");
