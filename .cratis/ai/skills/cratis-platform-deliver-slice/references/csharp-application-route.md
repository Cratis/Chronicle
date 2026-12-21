<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/csharp-application-route.md -->
# First slice in a C# + React application

## Contents

- Backend
- Specification
- React page
- Build and run
- Leave this card

Start with a `cratis new` MongoDB scaffold. Replace `CratisApp` with your root namespace. Put the module beside `Program.cs` and slices in its subfolders. The scaffold supplies the framework types and MongoDB `Observe()`. CI builds this example and runs its specs.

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

With the scaffold default `CratisReadProtection` `On`, Arc folds the passive `Handle` parameter from the key's events and guards the append against competing bookings. Accept `null` when there is no history.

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

This model-bound projection has a live query with an optional title filter.

```csharp
// Workshops/Listing/Workshop.cs
using CratisApp.Workshops.Booking;
using CratisApp.Workshops.Registration;

namespace CratisApp.Workshops.Listing;

[ReadModel]
[FromEvent<WorkshopRegistered>]
public record Workshop(WorkshopId Id, string Title, int Seats, [Count<SeatBooked>] int Booked)
{
    public static ISubject<IEnumerable<Workshop>> AllWorkshops(IMongoCollection<Workshop> collection, string? title = null) =>
        string.IsNullOrEmpty(title) ? collection.Observe() : collection.Observe(workshop => workshop.Title.Contains(title));
}
```

## Specification

`Slice<T>` runs validation and the read-protected command in process without a Chronicle server. Add the project below with `dotnet sln add Specs/Specs.csproj`; in a `PropertyGroup` in `CratisApp.csproj` set `<DefaultItemExcludes>$(DefaultItemExcludes);Specs/**</DefaultItemExcludes>` so the app does not compile the specs. Match the app's target framework. Before restoring, replace `Version="*"`: use the resolved `Cratis` version (`dotnet list CratisApp.csproj package`) for the Arc test package and the Cratis/AI compatibility table for the other test packages. Put each spec in its own file.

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

Import the generated proxies from the slice folders. `DataPage` selection drives booking; refusals arrive in `result.validationResults`.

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

Bind the title search to `queryArguments`; a blank search leaves the title unfiltered.

```tsx
// Workshops/Workshops.tsx
import { useState } from 'react';
import { useDialog } from '@cratis/arc.react/dialogs';
import { TextInput } from '@cratis/components/Common';
import { Column, DataPage } from '@cratis/components/DataPage';
import { BookSeat } from './Booking';
import { AllWorkshops, type AllWorkshopsParameters, type Workshop } from './Listing';
import { RegisterWorkshopDialog } from './Registration/RegisterWorkshopDialog';

export const Workshops = () => {
    const [RegisterDialog, showRegister] = useDialog(RegisterWorkshopDialog);
    const [bookSeat] = BookSeat.use();
    const [refusal, setRefusal] = useState('');
    const [title, setTitle] = useState('');
    const search = title.trim();

    const book = async (workshop: Workshop) => {
        bookSeat.id = workshop.id;
        const result = await bookSeat.execute();
        setRefusal(result.isSuccess ? '' : result.validationResults.map(finding => finding.message).join(' '));
    };

    return (
        <>
            {refusal && <p role="alert">{refusal}</p>}
            <DataPage<AllWorkshops, Workshop, AllWorkshopsParameters> query={AllWorkshops}
                queryArguments={{ title: search || undefined }} title="Workshops"
                emptyMessage={search ? 'No matching workshops' : 'No workshops yet'} dataKey="id">
                <DataPage.MenuItems>
                    <DataPage.MenuItem label="Register" command={() => { void showRegister(); }} />
                    <DataPage.MenuItem<Workshop> label="Book seat" disableOnUnselected
                        command={selection => {
                            if (selection.selectionMode === 'single' && selection.selectedItem) void book(selection.selectedItem);
                        }} />
                </DataPage.MenuItems>
                <label>Search by title <TextInput type="search" value={title} onChange={setTitle} /></label>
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

- `dotnet build` generates TypeScript proxies and `index.ts` beside the C# files. Rebuild after changing a command or query; don't edit the generated files.
- Specs: `dotnet run --project Specs/Specs.csproj` (xUnit v3 executable; or `dotnet test`).
- Frontend types: `yarn tsc --noEmit` (or the package manager you chose).
- Run: `docker compose up -d`; wait until `curl --insecure https://localhost:35000/health` prints `Healthy`; `dotnet run` (backend `http://localhost:5000`); `yarn dev` in a second terminal (Vite `http://localhost:9000`, route `/workshops`).
- Use the registration `response` as `<id>`. After booking, poll the live query snapshot until the row shows `booked` 1. Omit `title` for all workshops.

```sh
curl -s -X POST http://localhost:5000/api/workshops/registration -H 'Content-Type: application/json' \
  -d '{"title":"Event modelling","seats":1}'
curl -s -X POST http://localhost:5000/api/workshops/booking -H 'Content-Type: application/json' -d '{"id":"<id>"}'
curl -sG 'http://localhost:5000/api/workshops/listing/all-workshops?waitForFirstResult=true' \
  --data-urlencode 'title=Event modelling'
```

Expected: registration and the first booking return `"isSuccess":true`; repeating the booking returns `"isSuccess":false` with `Workshop is full` in `validationResults`, and that row's `booked` is 1.

## Leave this card

Read the owning skill, where installed, only for what the card does not cover: `cratis-arc-declare-command` (return shapes, authorization), `cratis-arc-validate-command`, `cratis-chronicle-protect-decision` (other guards, scopes), `cratis-chronicle-project-view` (joins, other projections), `cratis-arc-expose-query` (paging, other parameters), `cratis-components-display-list`, `cratis-components-submit-form` and `cratis-arc-react-bind-slice` (layout, fields, binding). Reactors, constraints and diagnosis: `cratis-chronicle-react-to-fact`, `cratis-chronicle-constrain-append`, `cratis-platform-diagnose-slice`.
