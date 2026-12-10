// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces;

/// <summary>Storage did not verify the terminal outcome of the outstanding removal checkpoint.</summary>
public class NamespaceRemovalOutcomeUnverified() : Exception("The namespace removal outcome could not be verified.");
