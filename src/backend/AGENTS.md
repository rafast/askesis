# Backend guide

How we write backend code here, by example. The rules themselves are in the root [AGENTS.md](../../AGENTS.md) and the ADRs. Read the example before you write something similar.

## A module

- The root folder of a module holds only what other modules may see, plus the class that implements it: [IProsocheModule](Modules/Askesis.Prosoche/IProsocheModule.cs), its DTOs, such as [CheckIn](Modules/Askesis.Prosoche/CheckIn.cs), and [ProsocheModuleExtensions](Modules/Askesis.Prosoche/ProsocheModuleExtensions.cs), which registers everything.
- Everything else is `internal`, in a folder named after what it does: `CheckIns`, `Ingestion`, `Sources`, `Persistence`.
- An external system sits behind an interface of the module, such as [IHealthDataSource](Modules/Askesis.HealthData/Sources/IHealthDataSource.cs).
- Code calls the DbContext and the module class directly. There is no mediator, generic repository or mapping library.
- `TimeProvider` and the user's `TimeZoneInfo` are injected. Today is `LocalDay.Today(timeProvider, userTimeZone)`, and a new row gets `Guid.CreateVersion7(timeProvider.GetUtcNow())`. [ProsocheModule](Modules/Askesis.Prosoche/ProsocheModule.cs) shows both.

## An endpoint

Example: [CheckInEndpoints](Modules/Askesis.Prosoche/CheckIns/CheckInEndpoints.cs).

- It is a minimal API in the module that owns the data, under `/api/`, mapped by the module's `Map...Module` method, which [Program.cs](Askesis.Host/Program.cs) calls.
- It requires a valid token without any extra code. `AllowAnonymous` belongs to `/health` only, and a test checks it.
- It returns `TypedResults`, and an error is a problem details answer that says what to do. `WithName`, `WithSummary` and `ProducesProblem` complete the OpenAPI document, from which the app's client is generated.
- Requests and responses are records. In JSON, every field is required and enums travel by name.
- After changing an endpoint, run `scripts/update-contract.sh` and commit what it changes.

## The database

- A table is an `internal` row class in `Persistence`, such as [CheckInRow](Modules/Askesis.Prosoche/Persistence/CheckInRow.cs), configured in the module's [DbContext](Modules/Askesis.Prosoche/Persistence/ProsocheDbContext.cs). Enums are stored by name.
- After a model change, run `scripts/add-migration.sh <Module> <Name>` and read what it created.
- The previous version keeps running during the migration (ADR-0021). A new column is nullable or has a default value. Renaming or removing one takes two releases: first the code stops using it, then a later migration removes it.

## A log

- Use `[LoggerMessage]` in a `partial` class, as in [IngestionWorker](Modules/Askesis.HealthData/Ingestion/IngestionWorker.cs).
- Log what happened, with days, counts and technical identifiers. Health values, what the user wrote, tokens, keys and the answers of external systems stay out, also inside an exception's message.
- [IngestionWorkerTests](tests/Askesis.HealthData.Tests/IngestionWorkerTests.cs) shows how a test checks it, with [TestLog](tests/Askesis.HealthData.Tests/TestLog.cs).

## Tests

- The name of a test is the rule it checks: `Scales_go_from_1_to_5`.
- **Unit:** rules without a database, as in [CheckInAnswersTests](tests/Askesis.Prosoche.Tests/CheckInAnswersTests.cs).
- **Integration:** the real host on a real PostgreSQL, marked with `[Trait("Category", "Integration")]`, as in [CheckInApiTests](tests/Askesis.Prosoche.Tests/CheckInApiTests.cs) and its [AskesisApi](tests/Askesis.Prosoche.Tests/AskesisApi.cs). The tests of a class share one database, so each one uses its own day or month.
- Only what is outside the process is replaced: the clock, and an external system by a fake that answers like it, such as [FakeGarmin](tests/Askesis.HealthData.Tests/Garmin/FakeGarmin.cs).
- Test through the endpoint or the public interface. `InternalsVisibleTo` is for code that nothing public reaches.
- `scripts/test-module.sh <Module>` runs the tests of one module, and takes the options of the test runner, such as `--filter-class '*CheckInApiTests'`.

## A package

A new package needs a reason in the card or in the pull request. Its version goes in [Directory.Packages.props](Directory.Packages.props), and the project references it without a version. The build fails on a package with a known vulnerability.

An API in [BannedSymbols.txt](BannedSymbols.txt) fails the build, and the message names its replacement.
