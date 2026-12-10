// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_NamespaceFenceErrors;

public class when_finding_a_fence_error : Specification
{
    NamespaceCommitRejected _typed = null!;
    bool _underWrapper;
    Exception? _underWrapperFound;
    bool _twoLevels;
    Exception? _twoLevelsFound;
    bool _unrelated;

    void Establish() => _typed = new(NamespaceCommitRejectionReason.IncarnationMismatch);

    void Because()
    {
        _underWrapper = NamespaceFenceErrors.TryFind(new OrleansException("wrapped", _typed), out var one);
        _underWrapperFound = one;
        _twoLevels = NamespaceFenceErrors.TryFind(new OrleansException("outer", new AggregateException(new InvalidOperationException("middle", _typed))), out var two);
        _twoLevelsFound = two;
        _unrelated = NamespaceFenceErrors.TryFind(new OrleansException("wrapped", new InvalidOperationException()), out _);
    }

    [Fact] void should_find_an_error_under_the_wrapper() => _underWrapper.ShouldBeTrue();
    [Fact] void should_return_the_original_instance() => _underWrapperFound.ShouldEqual(_typed);
    [Fact] void should_find_an_error_two_levels_deep() => _twoLevels.ShouldBeTrue();
    [Fact] void should_return_the_original_instance_from_two_levels() => _twoLevelsFound.ShouldEqual(_typed);
    [Fact] void should_not_find_an_unrelated_error() => _unrelated.ShouldBeFalse();
}
