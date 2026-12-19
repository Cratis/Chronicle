<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/csharp-application-route.md -->
# First slice in a C# + React application

## Contents

- Backend
- Specification
- React page
- Build and run
- Leave this card

Start here for a first or routine slice in a scaffolded `cratis new` application (MongoDB choice). The workshop names are illustrative; replace the root namespace `CratisApp` with your project's. Create a module folder next to `Program.cs`; a slice is a subfolder, and `dotnet build` generates its TypeScript proxy next to each C# file. `GlobalUsings.cs` and the Cratis package already provide `Command`, `EventType`, `ReadModel`, `CommandValidator` and the MongoDB `Observe()`; the sample is compiled and its specification run in CI.

## Backend

```csharp
// Workshops/WorkshopId.cs
namespace CratisApp.Workshops;

public record WorkshopId(Guid Value) : EventSourceId<Guid>(Value)
{
    public static WorkshopId New() => new(Guid.NewGuid());
    public static implicit operator WorkshopId(Guid value) => new(value);
}
```

A command returns its events; returning `(WorkshopId, event)` makes the id the event source and the command's response.

```csharp
// Workshops/Registration/RegisterWorkshop.cs
namespace CratisApp.Workshops.Registration;

[EventType]
public record WorkshopRegistered(string Title, int Seats);

[Command]
public record RegisterWorkshop(string Title, int Seats)
{
    public (WorkshopId, WorkshopRegistered) Handle() => (WorkshopId.New(), new(Title, Seats));
}

public class RegisterWorkshopValidator : CommandValidator<RegisterWorkshop>
{
    public RegisterWorkshopValidator()
    {
        RuleFor(command => command.Title).NotEmpty().WithMessage("Title is required");
        RuleFor(command => command.Seats).GreaterThan(0).WithMessage("A workshop needs at least one seat");
    }
}
```

With `CratisReadProtection` `On` (the scaffold default), a passive read model taken as a `Handle` parameter is folded from the key's events and guards the append: a competing booking makes it fail instead of overbooking. A missing instance means no history yet, so accept `null` deliberately.

```csharp
// Workshops/Booking/BookSeat.cs
using Cratis.Arc.Validation;
using Cratis.Monads;
using CratisApp.Workshops.Registration;

namespace CratisApp.Workshops.Booking;

[EventType]
public record SeatBooked;

[Passive, ReadModel]
public record WorkshopCapacity(
    WorkshopId Id,
    [AddFrom<WorkshopRegistered>(nameof(WorkshopRegistered.Seats)), Decrement<SeatBooked>] int Available);

[Command]
public record BookSeat(WorkshopId Id)
{
    public Result<SeatBooked, ValidationResult> Handle(WorkshopCapacity? capacity) =>
        capacity is { Available: > 0 }
            ? new SeatBooked()
            : ValidationResult.Error("Workshop is full", [nameof(Id)]);
}
```

The stored read model is a model-bound projection; its query is observable, so open screens update when events land.

```csharp
// Workshops/Listing/Workshop.cs
using CratisApp.Workshops.Booking;
using CratisApp.Workshops.Registration;

namespace CratisApp.Workshops.Listing;

[ReadModel]
[FromEvent<WorkshopRegistered>]
public record Workshop(WorkshopId Id, string Title, int Seats, [Count<SeatBooked>] int Booked)
{
    public static ISubject<IEnumerable<Workshop>> AllWorkshops(IMongoCollection<Workshop> collection) =>
        collection.Observe();
}
```

## Specification

`Slice<T>` (`Cratis.Arc.Chronicle.Testing.Slices`) runs the command in process, with validation and the read-protected decision, and needs no Chronicle server. The scaffold has no specs project: add `Specs/Specs.csproj` (below) and `dotnet sln add Specs/Specs.csproj`, and add `<DefaultItemExcludes>$(DefaultItemExcludes);Specs/**</DefaultItemExcludes>` to a `PropertyGroup` in `CratisApp.csproj`, or the web app compiles the specs. Match the app's target framework. Every `Version="*"` is a placeholder: before restoring, set the `Cratis.*` package to the exact `Cratis` version the app resolved (`dotnet list CratisApp.csproj package`), and the test packages to the versions in the Cratis/AI compatibility table. One specification per file.

```xml
<!-- Specs/Specs.csproj -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <IsTestProject>true</IsTestProject>
    <OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
    <PackageReference Include="Cratis.Arc.Chronicle.Testing" Version="*" />
    <PackageReference Include="Cratis.Specifications.XUnit.v3" Version="*" />
    <PackageReference Include="xunit.v3" Version="*" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="*" />
    <PackageReference Include="xunit.runner.visualstudio" Version="*" PrivateAssets="all" />
    <ProjectReference Include="../CratisApp.csproj" />
  </ItemGroup>
</Project>
```

```csharp
// Specs/when_booking_a_seat_with_one_free.cs
using Cratis.Arc.Chronicle.Testing.Slices;
using Cratis.Specifications;
using CratisApp.Workshops;
using CratisApp.Workshops.Booking;
using CratisApp.Workshops.Registration;
using Xunit;

namespace CratisApp.Specs;

public class when_booking_a_seat_with_one_free : Specification
{
    Slice<BookSeat> _slice = default!;

    async Task Establish()
    {
        _slice = new Slice<BookSeat>(new BookSeat(WorkshopId.New()))
            .GivenEvents(new WorkshopRegistered("Event modelling", 1));
        await _slice.Run();
    }

    [Fact] void should_succeed() => _slice.Then.ShouldBeSuccessful();
    [Fact] Task should_append_one_booking() => _slice.Then.ShouldHaveAppendedEventsInOrder(new SeatBooked());

    async Task Destroy() => await _slice.DisposeAsync();
}
```

```csharp
// Specs/when_booking_a_seat_in_a_full_workshop.cs
using Cratis.Arc.Chronicle.Testing.Slices;
using Cratis.Specifications;
using CratisApp.Workshops;
using CratisApp.Workshops.Booking;
using CratisApp.Workshops.Registration;
using Xunit;

namespace CratisApp.Specs;

public class when_booking_a_seat_in_a_full_workshop : Specification
{
    Slice<BookSeat> _slice = default!;

    async Task Establish()
    {
        _slice = new Slice<BookSeat>(new BookSeat(WorkshopId.New()))
            .GivenEvents(new WorkshopRegistered("Event modelling", 1), new SeatBooked());
        await _slice.Run();
    }

    [Fact] void should_be_refused() => _slice.Then.ShouldBeRejected("Workshop is full");
    [Fact] Task should_append_nothing() => _slice.Then.ShouldNotHaveAppendedEvents();

    async Task Destroy() => await _slice.DisposeAsync();
}
```

## React page

Import the generated proxies from the slice folders, not from the C# files. `DataPage` selection drives the row action; a refusal arrives in `result.validationResults`.

```tsx
// Workshops/Registration/RegisterWorkshopDialog.tsx
import { CommandDialog } from '@cratis/components/CommandDialog';
import { InputTextField, NumberField } from '@cratis/components/CommandForm';
import { RegisterWorkshop } from './RegisterWorkshop';

export const RegisterWorkshopDialog = () => (
    <CommandDialog<RegisterWorkshop> command={RegisterWorkshop} title="Register workshop" okLabel="Register"
        initialValues={{ seats: 10 }}>
        <InputTextField<RegisterWorkshop> value={workshop => workshop.title} title="Title" />
        <NumberField<RegisterWorkshop> value={workshop => workshop.seats} title="Seats" />
    </CommandDialog>
);
```

```tsx
// Workshops/Workshops.tsx
import { useState } from 'react';
import { useDialog } from '@cratis/arc.react/dialogs';
import { Column, DataPage } from '@cratis/components/DataPage';
import { BookSeat } from './Booking';
import { AllWorkshops, Workshop } from './Listing';
import { RegisterWorkshopDialog } from './Registration/RegisterWorkshopDialog';

export const Workshops = () => {
    const [RegisterDialog, showRegister] = useDialog(RegisterWorkshopDialog);
    const [bookSeat] = BookSeat.use();
    const [refusal, setRefusal] = useState('');

    const book = async (workshop: Workshop) => {
        bookSeat.id = workshop.id;
        const result = await bookSeat.execute();
        setRefusal(result.isSuccess ? '' : result.validationResults.map(finding => finding.message).join(' '));
    };

    return (
        <>
            {refusal && <p role="alert">{refusal}</p>}
            <DataPage<AllWorkshops, Workshop, object> query={AllWorkshops} title="Workshops"
                emptyMessage="No workshops yet" dataKey="id">
                <DataPage.MenuItems>
                    <DataPage.MenuItem label="Register" command={() => { void showRegister(); }} />
                    <DataPage.MenuItem<Workshop> label="Book seat" disableOnUnselected
                        command={selection => {
                            if (selection.selectionMode === 'single' && selection.selectedItem) void book(selection.selectedItem);
                        }} />
                </DataPage.MenuItems>
                <DataPage.Columns>
                    <Column field="title" header="Title" />
                    <Column field="seats" header="Seats" />
                    <Column field="booked" header="Booked" />
                </DataPage.Columns>
            </DataPage>
            <RegisterDialog />
        </>
    );
};
```

Add `<Route path='/workshops' element={<Workshops />} />` to `App.tsx` (the scaffold's route table and `DialogComponents` already exist).

## Build and run

- `dotnet build` generates `Workshops/**/*.ts` (`RegisterWorkshop.ts`, `BookSeat.ts`, `Workshop.ts`, each folder's `index.ts`). Never edit them; rebuild after changing a command or query.
- Specs: `dotnet run --project Specs/Specs.csproj` (xUnit v3 executable; or `dotnet test`).
- Frontend types: `yarn tsc --noEmit` (or the package manager you chose).
- Run: `docker compose up -d`; wait until `curl --insecure https://localhost:35000/health` prints `Healthy`; `dotnet run` (backend `http://localhost:5000`); `yarn dev` in a second terminal (Vite `http://localhost:9000`, route `/workshops`).
- Prove it without a browser. The registration response carries the new id (`response`); use it as `<id>`. The projection is eventually consistent, so poll `all-workshops` until that id's row shows `booked` 1 after booking.

```sh
curl -s -X POST http://localhost:5000/api/workshops/registration -H 'Content-Type: application/json' \
  -d '{"title":"Event modelling","seats":1}'
curl -s http://localhost:5000/api/workshops/listing/all-workshops
curl -s -X POST http://localhost:5000/api/workshops/booking -H 'Content-Type: application/json' -d '{"id":"<id>"}'
```

Expected: registration and the first booking return `"isSuccess":true`; repeating the booking returns `"isSuccess":false` with `Workshop is full` in `validationResults`, and that row's `booked` is 1.

## Leave this card

Read the owning skill, where installed, only for what the card does not cover: `cratis-arc-declare-command` (return shapes, authorization), `cratis-arc-validate-command`, `cratis-chronicle-protect-decision` (other guards, scopes), `cratis-chronicle-project-view` (joins, other projections), `cratis-arc-expose-query` (parameters, paging), `cratis-components-display-list`, `cratis-components-submit-form` and `cratis-arc-react-bind-slice` (layout, fields, binding). Reactors, constraints and diagnosis: `cratis-chronicle-react-to-fact`, `cratis-chronicle-constrain-append`, `cratis-platform-diagnose-slice`.
