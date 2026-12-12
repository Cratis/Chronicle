// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Chronicle.Namespaces.for_NamespaceCommandExceptionMapper;

public class when_mapping_an_absent_lifecycle : Specification
{
    CommandContext _context;
    CommandResult _result;

    void Establish()
    {
        var command = new RemoveNamespace("store", "tenant");
        _context = new(CorrelationId.New(), command.GetType(), command, [], new CommandContextValues());
    }

    void Because() => new NamespaceCommandExceptionMapper().TryMap(_context, NamespaceIncarnationUnavailable.ForAbsentLifecycle("store", "tenant"), out _result!);

    [Fact] void should_keep_the_unavailable_code_and_add_the_specific_one() => _result.ExceptionMessages.ShouldEqual(["NamespaceIncarnationUnavailable", "NamespaceLifecycleNotFound"]);
}
