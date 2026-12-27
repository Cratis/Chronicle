// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_registering;

public class with_times_of_day_as_text_and_the_kernel_does_not_know_it : given.a_read_model_with_times_of_day_as_text
{
    Exception _all;
    Exception _single;

    void Establish() => ConnectToKernelWith();

    async Task Because()
    {
        _all = await Catch.Exception(_readModels.Register);
        _single = await Catch.Exception(() => _readModels.Register<Shift>());
    }

    [Fact] void should_refuse_to_register_all() => _all.ShouldBeOfExactType<TimesOfDayAsTextNotSupported>();
    [Fact] void should_refuse_to_register_it_alone() => _single.ShouldBeOfExactType<TimesOfDayAsTextNotSupported>();
    [Fact] void should_name_the_read_model() => _all.Message.ShouldContain(typeof(Shift).GetReadModelIdentifier().Value);
    [Fact] void should_not_register_anything() => _service.DidNotReceive().RegisterMany(Arg.Any<RegisterManyRequest>());
}
