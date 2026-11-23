# Plug-in and workflow migration plan and log

This document is the working plan for migrating the remaining plug-ins and custom workflow activities (CWAs) to the pattern decided in [ADR 0001](adr/0001-plugin-workflow-di-scaffold.md), and the record of the migrations already done. It is written so that an agent can pick up one work package and complete it without further context.

- **Part 1** is the plan: what is left, what can run in parallel, and the procedure for each work package.
- **Part 2** is the log: what each completed migration changed, preserved and left for investigation.

Read the [pattern guide](../docs/development/plugin-and-workflow-activity-pattern.md) before starting a work package. It holds the rules; this document holds the work.

## Status

|                            | Migrated | Remaining |
| -------------------------- | -------- | --------- |
| Plug-ins                   | 7        | 10        |
| Custom workflow activities | 3        | 14        |

No migrated component has been validated in a live Dataverse environment.

# Part 1: Plan

## How the work packages were derived

A work package is a set of entry points that must move together because they share legacy business logic. The grouping comes from a static analysis, on 2026-11-19, of the classes each unmigrated entry point reaches in `Defra.Imports.BusinessLogic` and `Defra.Imports.Repositories`.

- **Shared business-logic classes** bind entry points into one work package.
- **Shared legacy repositories or shared target classes** put work packages in the same lane, where they run in order.
- **Generic plumbing** was ignored: the legacy base classes, `RepositoryFactory`, `CrmRepository`, extension methods, constants and logging. Every legacy component uses it, and it is retired last (WP-99).

Limits of the analysis, stated so that they are not mistaken for facts:

- It covers code dependencies only. It does not cover runtime interaction, such as two plug-ins registered on the same table whose order matters. Parallel here means "can be changed independently", not "can be validated in isolation".
- Step and activity registrations in the solution metadata were not read. Each work package must read its own (procedure step 1).
- The "likely reuse" notes are suggestions from class names and signatures. Confirm them by reading the code.

## Parallel lanes

Work packages in different lanes share no business logic, repository or target class, so they can be migrated at the same time. Within a lane, work packages run in the order shown.

| Lane | Order                          | Work packages                                 | What ties the lane together                                            |
| ---- | ------------------------------ | --------------------------------------------- | ---------------------------------------------------------------------- |
| 0    | First, before lanes A, B and C | WP-00                                         | Prerequisite for every package that reads a configuration parameter.   |
| A    | WP-01, then WP-02              | Autonumber activities; `RandomRiskAssessment` | `AutonumberRepository` and `AutonumberCounters`.                       |
| B    | WP-03                          | Place of origin counters                      | `PlaceOfOriginRepository` and `PlaceOfOriginCounters`.                 |
| C    | WP-04                          | Devolved office                               | `PopulateDevolvedOfficeBusinessLogic`.                                 |
| D    | WP-05                          | Field mapping activities                      | `MapFieldsFromOneRecordToAnotherBusinessLogic` and the mapper classes. |
| E    | WP-06                          | FetchXML activities                           | `FetchService` and `FetchTemplateParser`.                              |
| F    | Any order, all independent     | WP-07 to WP-16                                | Nothing. Each is a single entry point with its own logic.              |
| Z    | Last, after everything         | WP-99                                         | Retires the legacy plumbing.                                           |

Lanes A, B and C depend on WP-00 only because each reads configuration parameters through `ConfigurationParameterRepository`. Lanes D, E and F do not, and can start immediately.

The largest number of packages that can be in progress at once is fifteen: one each from lanes A to E, and all ten in lane F.

### Files that every work package edits

These files are shared by all packages, so parallel packages will conflict in them. The conflicts are additive, one line or one block each. Resolve them by keeping both sides.

| File                                                                                                                                             | Why it is edited                                                                                                       |
| ------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------- |
| `src/pluginassemblies/Defra.Imports.Plugins/PluginCompositionRoot.cs`                                                                            | New plug-in handler and service registrations.                                                                         |
| `src/pluginassemblies/Defra.Imports.Workflows/WorkflowCompositionRoot.cs`                                                                        | New workflow handler and service registrations.                                                                        |
| `tests/Defra.Imports.UnitTests/Plugins/PluginCompositionRootTests.cs`, `tests/Defra.Imports.UnitTests/Workflows/WorkflowCompositionRootTests.cs` | A resolution test for each new handler.                                                                                |
| `src/common/Defra.Imports.BusinessLogic/Defra.Imports.BusinessLogic.projitems`                                                                   | Lists files explicitly, so each deleted legacy class removes an entry.                                                 |
| `tests/Defra.Imports.UnitTests/Support`                                                                                                          | Shared by every entry-point test. Do not change it without asking: a package that needs something it lacks stops and raises it, as the procedure's "Stop and ask" says. "Test support" under "Test tiers" lists what it already does. |
| This document                                                                                                                                    | Status and the package's log entry. Each package edits only its own section and its own row, which keeps merges clean. |

Rules for running packages in parallel:

- Use one branch or worktree per work package. Do not run two packages in one working tree. Create it from the integration branch that holds this plan, the pattern guide, ADR 0001 and the test support; a worktree cut from `main` before those are merged has none of them.
- Integrate one package at a time, and build and test after each integration.
- Do not delete a legacy repository while a package in another lane still uses it. The "Legacy repositories" table below says which package deletes each one.
- Do not edit a class that another lane owns. If a package needs a change to a shared class that this plan does not anticipate, stop and raise it.

### Legacy repositories

| Repository                                                 | Used by             | Deleted by |
| ---------------------------------------------------------- | ------------------- | ---------- |
| `ConfigurationParameterRepository`                         | WP-02, WP-03, WP-04 | WP-99      |
| `AutonumberRepository`                                     | WP-01, WP-02        | WP-02      |
| `PlaceOfOriginRepository`                                  | WP-03               | WP-03      |
| `PostcodeRegionRepository`                                 | WP-04               | WP-04      |
| `ImportApplicationRepository`, `ImportRiskLevelRepository` | WP-02               | WP-02      |
| `AnnotationsRepository`                                    | WP-07               | WP-07      |
| `CrmRepository`, `RepositoryFactory` and their interfaces  | Most packages       | WP-99      |

## Procedure for every work package

Follow these steps in order. The pattern guide explains the rules behind them.

1. **Read.** Read the entry points, every legacy class in the package, their tests, and the step or activity registration in `src/solutions/defra_Imports`. For a plug-in, the steps are the files in `src/solutions/defra_Imports/src/SdkMessageProcessingSteps` that name the plug-in type (search for its class name), and its images are listed in each; for an activity, see `DefraImportsWorkflows.dll.data.xml` under `PluginAssemblies`. Read the reference implementation of the same shape named in the pattern guide. Compare the argument names in the solution's activity registration, and in the workflows that call the activity, with the class; the `[CrmPluginRegistration]` attribute in the code is a remnant of the legacy spkl tool, which is no longer used. It is not authoritative and may disagree with the solution metadata (it did for WP-16).
2. **Characterise.** Before changing any production code, make sure tests pin the current behaviour, run them against the legacy code and confirm that they pass.
   - **Test through the entry point.** Drive a plug-in through `IPlugin.Execute` with `PluginRuntime`, and an activity through `WorkflowInvoker` with `WorkflowRuntime`. The entry point keeps its identity, so the same test runs before and after the migration. Tests on a legacy business-logic class do not count, because they are rewritten when that class is deleted.
   - **Find out how the legacy code applies its result.** A plug-in that sets values on its `Target` is observable only through the `Target` you pass in. Test with the type the legacy code uses and, if it converts with `ToEntity`, with a late-bound `Target` as well: `ToEntity` shares the attributes of its source, so a write to the converted entity changes the original (WP-09 confirmed this by running it). Do not assume that a conversion copies.
   - **Assert on what is observable:** the requests sent to `IOrganizationService` and their order, changes to the `Target`, activity outputs, and exceptions. Do not assert on internal classes. For an activity, also pin the argument contract (names, types, display names, reference targets, required) and what happens when a required argument is omitted, null or empty; the registered workflows depend on all of it.
   - **Mark tests that pin a suspected defect** with a comment that says so, so that they can be deleted deliberately when the defect is fixed. Once step 6 passes with them in place, delete those tests, in the `refactor: migrate` commit, and any assertion that pins incidental detail (an exact exception type or message, an unset optional value); they proved the migration and would only obstruct later enhancement. Keep the tests of the argument contract and of the observable requests and outcomes, and state in the log entry what was deleted.
   - **Scale the depth to the risk.** Cover each branch that reads or writes and each failure path, then stop. A pass-through activity needs two or three tests; counters and risk logic need thorough coverage. Coverage figures are not the aim.
   - **Reuse existing tests** where they already exercise the entry point, and add only what is missing. Tests on the older `WorkflowActivityTests<T>` base also run through `WorkflowInvoker`, but with loose mocks and `RetrieveMultiple` set-up; keep them only if they meet the rules above.
   - **Keep to the test tiers** set out below. The entry-point tier is the one written in this step.
   - **Where entry points share logic,** write the full set of cases through one primary entry point and a short set through each of the others, as "Entry points that share logic" describes.
   - **Commit these tests on their own** before the migration, so that the history shows them passing against the legacy code.
3. **Migrate.** Create the handler beside the entry point, the application service, and any query class or projection. Register them, in the head's composition root when only that head uses them, or through a shared extension method when both do. Keep the entry point's class name, namespace and arguments unchanged. Delete the `[CrmPluginRegistration]` attribute (legacy spkl, no longer used), as the earlier migrations did, and seal the class. A handler that reads a required argument checks it itself, because the legacy `GetRequired` extension is retired with `Defra.Imports.BusinessLogic`; keep the legacy check order and exception type. Add the handler tests the tiers call for, and a resolution test in the composition root tests. A package with no business rule (a pass-through such as WP-16) needs no application service: the handler calls `IOrganizationService` directly, and the entry-point tests cover it.
4. **Preserve.** Do not change what is written, when, or under which identity. Do not fix suspected defects: mark each with a code comment and list it in the package's log entry. The characterisation tests from step 2 must pass with their assertions unchanged. Only the following may change in them, and each change must be listed in the log entry:
   - **Mock set-up for reads.** No exception applies. `ReturnsRecords` and `VerifyQueried` answer a read whichever way it reaches the service, so the set-up of a read does not change across a migration. Both a legacy repository `Find` and an early-bound LINQ read arrive as `Execute(RetrieveMultipleRequest)`; only a direct `RetrieveMultiple(QueryExpression)` call arrives as `RetrieveMultiple`. If a package's set-up has to change, the helper is wrong: stop and raise it.
   - **Failure expectations affected by the two accepted differences** in the ADR: the step-contract check, and `PluginBase<THandler>` wrapping exceptions that are not `InvalidPluginExecutionException`. Prefer an assertion that searches the exception text, as WP-09's read failure test does, to one that changes.

   The legacy `Plugin` base requests its service with `Guid.Empty`; `PluginBase<THandler>` requests it for the executing user. This is a third difference, and neither the ADR nor the earlier entries record it. It cannot be seen in a unit test. State it under "Items for later investigation" for every plug-in until the ADR records a decision.
5. **Delete.** Remove the legacy classes, their `.projitems` entries and their tests, once every active test case has been ported. Delete only what the "Legacy repositories" table assigns to this package. A package whose logic lives in the entry point itself (WP-16) deletes nothing here, because the legacy code is replaced in place in step 3.
6. **Verify.** All three commands must succeed, and the touched files must add no analyser warnings. The builds report well over a thousand warnings in untouched files, so search the output for the names of the files you changed rather than reading the totals:

   ```powershell
   dotnet build src\pluginassemblies\Defra.Imports.Plugins\Defra.Imports.Plugins.csproj --configuration Release
   ```

   ```powershell
   dotnet build src\pluginassemblies\Defra.Imports.Workflows\Defra.Imports.Workflows.csproj --configuration Release
   ```

   ```powershell
   dotnet test tests\Defra.Imports.UnitTests\Defra.Imports.UnitTests.csproj -p:Configuration=UnitTest
   ```

7. **Consolidate tests.** Only for a package whose entry points share logic (WP-04, WP-05 and WP-06): once step 6 passes, move the full set of cases from the primary entry point's tests to the application service's tests, as "Entry points that share logic" describes. Run step 6 again. Every other package skips this step and keeps its cases at the entry point.
8. **Record.** Set the package's status in the table below, and add its entry to Part 2 using the headings of the existing entries: entry point identity, layers, deleted, behaviour preserved, step-contract validation, items for later investigation. A package with no step contract (an activity) says so under the step-contract heading and lists the host-contract differences instead. State the number of characterisation tests, and list every assertion or set-up that changed.
9. **Commit.** Make the following commits per work package, in this order:
   - `test: characterise <component>`, holding the step 2 tests only. It changes no production code, so it needs no solution version line.
   - `refactor: migrate <component>`, holding the migration, with `+solutionVer(defra_Imports): patch` in the body. The step 2 tests must pass at this commit.
   - `test: move <component> cases to service tests`, for step 7 only. It changes no production code, so it needs no solution version line.
   - `docs: record <component> migration`, holding the step 8 edits to this document and nothing else. Step 8 comes first so that the record is written once the package is verified; its commit is last so that the code commits stay free of edits to the one file that every package changes.

**Stop and ask** when any of the following is true:

- Preserving behaviour is impossible within the pattern.
- A registration in the solution metadata disagrees with what the code assumes.
- The package needs to edit a class owned by another lane.
- A change in behaviour, other than the step-contract check, would result.

### Test tiers

A migrated component has up to four tiers of tests. Each tier has one job, so that the same behaviour is not asserted several times. `FlagRecordOnWatchList` and `DetermineInspectionRequirement` show all four.

| Tier                                                                                     | Drives                                                                                              | Its job                                                                                                                                                                   | Not its job                  | Written                                                                        |
| ---------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------- | ------------------------------------------------------------------------------ |
| Entry point (`Plugins\<Area>\<Name>Tests.cs`, `Workflows\<Area>\<Name>ActivityTests.cs`) | The real plug-in or activity, with the real composition root and a simulated `IOrganizationService` | Behaviour, in full: every read, write and failure path. This is the proof that behaviour was preserved. Entry points that share logic are the exception, described below. | Internal structure.          | Step 2, before the migration. Step-contract failure cases are added in step 3. |
| Handler (`<Name>HandlerTests.cs`)                                                        | The handler, with its application service replaced                                                  | The step-contract check, and how the context, images or arguments are adapted and passed on.                                                                              | Business rules.              | Step 3.                                                                        |
| Application service (`Application\<Domain>\<Service>Tests.cs`)                           | The service, with a simulated `IOrganizationService`                                                | For a single entry point: only the branches and edge cases that are awkward to reach through it. For shared logic: the full set of cases, once.                           | Repeating entry-point cases. | Step 3 where needed; step 7 for shared logic.                                  |
| Queries (`Dataverse\Queries\<Name>QueriesTests.cs`)                                      | The query class                                                                                     | The table, filters, columns and ordering of each query sent, which entry-point tests do not pin well.                                                                     | Business rules.              | Step 3, for each new query.                                                    |

#### Entry points that share logic

Where several entry points run the same logic (WP-04, WP-05 and WP-06), the full set of cases is written once. It starts at one entry point, so that it can prove the migration, and ends in the application service's tests, beside the logic it covers.

Before the migration (step 2):

- **Read every caller first** and list what differs between them: the table, columns, lookups, images or arguments each passes to the shared logic.
- **Choose one primary entry point** and write the full set of cases through it.
- **Give each other entry point a short set:** one case for each difference on the list, one success case and one failure case. If the list of differences is long or uncertain, write the full set for that entry point too; do not assume that two callers behave alike.

After the migration (step 7), once every step 2 test passes against the migrated code:

- **Move the full set, one case for one case,** from the primary entry point's tests to the application service's tests. Keep the names and the assertions; only the arrangement changes, because the service is called directly.
- **State the number of cases before and after** in the package's log entry, so that a reviewer can see that none was dropped.
- **Leave every entry point, including the primary, with a short set:** its step-contract checks, one case for each difference, one success case and one failure case. These keep proving that the entry point is wired to the shared logic.
- **Change no production code** in this step.

Packages with a single entry point do not do this. Their cases stay at the entry point, where they do not depend on how the logic is divided internally.

The components migrated before this rule (the two `FlagRecordOnWatchList` plug-ins, the two `AssociateWatchFlags` plug-ins and `DetermineInspectionRequirement`) already hold their full set of cases in the application service tests, which is the same end state.

#### Other rules

- When a legacy test on a business-logic class is deleted in step 5, move each of its cases to the tier whose job it is. Most belong at the entry point.
- Where a component reads and writes several tables, prefer a small in-memory stand-in for Dataverse, as `InspectionDataverse` is for the inspection tests, to setting up each call on a mock.

#### Test support

`tests\Defra.Imports.UnitTests\Support` was written for migrated components. WP-16 (an activity) and WP-09 (a plug-in) adjusted it by running a legacy entry point through it. Use the following; do not change the support without asking.

- **Legacy activity: works as it stands, with one addition.** The legacy `WorkflowActivity` base requests its service with `IWorkflowContext.UserId`, which is what `WorkflowRuntime` sets up, so `WorkflowActivityTestBase<TActivity>` drives the legacy and the migrated activity alike. It could pass only one argument, so `WorkflowRuntime.Invoke(activity, inputs)`, `WorkflowActivityTestBase.Invoke(inputs)` and `AssertInvokeFailsWithoutCallingService<TInner>(inputs)` now take a dictionary; the single-argument forms are unchanged. A required argument that is omitted fails in the workflow runtime before the activity runs, as it does in Dataverse.
- **Legacy plug-in: works as it stands.** The legacy `Plugin` base asks the factory for `Guid.Empty`, whereas `PluginBase` asks for `IPluginExecutionContext.UserId`. `PluginRuntime` used to answer only the second, so a legacy plug-in received a null service (WP-09 confirmed this: 12 of its 14 tests failed). `PluginRuntime` now answers both with the same strict `Service`, so `PluginTestBase<TPlugin>` drives a legacy and a migrated plug-in alike. A test cannot tell which identity was asked for, because both answers are the same service.
- **Reads: one set-up answers both shapes.** `ReturnsRecords(logicalName, records)` answers a query for the table whether it arrives as `RetrieveMultiple(QueryExpression)` or as `Execute(RetrieveMultipleRequest)`, and returns the list of queries sent. `VerifyQueried(logicalName, times)` counts both and marks them verified, so `VerifyNoOtherCalls` still works. Use these two for every read, before and after a migration. `ReturnsRecordsInSequence` and `VerifyQueriedAny` still answer the `Execute` shape only; extend them in the same way if a legacy read needs them. The legacy generic repository's `Find` reaches the service as `Execute`, so the first package to meet a direct `RetrieveMultiple` caller (`CrmRepository.RetrieveByAttribute`, or a `QueryExpression` built by hand) is the first to exercise the other half.
- **`Associate` calls.** `RecordsAssociations()` (`OrganizationServiceMockExtensions`) accepts every `Associate` on the strict service and returns a list of `AssociateCall` (table, record, relationship, related records). `Associate` has one shape, so the same set-up serves before and after a migration. Use it for any package that associates records (WP-06 will).
- **Writing support code:** the Moq version is 4.9, where `Times` offers no public count check and a mock of an interface that is not public fails. `VerifyQueried` therefore replays the count on a mock of a public interface and verifies that.

A work package is done when its steps are complete and its status is updated. It is not validated until it has run in a Dataverse environment, which is tracked separately in the ADR.

## Work packages

Status values: `Not started`, `In progress`, `Done (unit-tested)`.

| ID    | Lane | Components                                                                                                                                                     | Type              | Depends on   | Status      |
| ----- | ---- | -------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------- | ------------ | ----------- |
| WP-00 | 0    | `ConfigurationParameterQueries` (new shared query class)                                                                                                       | Prerequisite      |              | Done (unit-tested) |
| WP-01 | A    | `IncrementAutonumber`, `DecrementAutonumber`, `ResetAutonumber`                                                                                                | 3 CWAs            |              | Not started |
| WP-02 | A    | `RandomRiskAssessment`                                                                                                                                         | 1 CWA             | WP-00, WP-01 | Not started |
| WP-03 | B    | `ImporterNotificationCountManager`, `PrimaryITAHCCountManager`, `InspectionsSinceLastCheckCounterManager`, `DecrementPlaceOfOriginCounters`                    | 3 plug-ins, 1 CWA | WP-00        | Not started |
| WP-04 | C    | `ImporterNotification.PopulateDevolvedOffice`, `Itahc.PopulateDevolvedOffice`                                                                                  | 2 plug-ins        | WP-00        | Not started |
| WP-05 | D    | `MapFieldsFromItahcToImportRecord`, `MapFieldsFromNotificationToImportRecord`, `PopulateImportRecordFromITAHC`, `PopulateImportRecordFromImporterNotification` | 4 CWAs            |              | Not started |
| WP-06 | E    | `PotentialRelatedImportRecordSearch`, `CountRecordsByFetchXml`                                                                                                 | 2 CWAs            |              | Not started |
| WP-07 | F    | `CloneProcessesImportQuery`                                                                                                                                    | 1 plug-in         |              | Not started |
| WP-08 | F    | `ImporterNotification.PopulateCountriesOfTransit`                                                                                                              | 1 plug-in         |              | Not started |
| WP-09 | F    | `PopulateImpType`                                                                                                                                              | 1 plug-in         |              | Done (unit-tested) |
| WP-10 | F    | `PopulateReplacesAndReplacedBy`                                                                                                                                | 1 plug-in         |              | Not started |
| WP-11 | F    | `PopulateIdentificationFormatJson`                                                                                                                             | 1 plug-in         |              | Not started |
| WP-12 | F    | `PopulateIntegrationFormattedValues`                                                                                                                           | 1 plug-in         |              | Not started |
| WP-13 | F    | `UpsertImporterNotification`                                                                                                                                   | 1 CWA             |              | Not started |
| WP-14 | F    | `AutomatedRiskLevelAssignment`                                                                                                                                 | 1 CWA             |              | Not started |
| WP-15 | F    | `PopulateCountriesOfTransitFromNotification`                                                                                                                   | 1 CWA             |              | Not started |
| WP-16 | F    | `AssociateImportRecordToMatchRecord`                                                                                                                           | 1 CWA             |              | Done (unit-tested) |
| WP-99 | Z    | Legacy plumbing                                                                                                                                                | Clean-up          | All others   | Not started |

Paths below are relative to `src/common/Defra.Imports.BusinessLogic` (legacy logic), `src/common/Defra.Imports.Repositories` (repositories) and `tests/Defra.Imports.UnitTests` (tests) unless a full path is given.

### WP-00: Shared configuration parameter query

- **Why:** three lanes read configuration parameters through `ConfigurationParameterRepository`. A configuration parameter query already exists as `InspectionQueries.GetConfigurationParameterValue`, inside a class that belongs to the inspection capability. Without a shared home, parallel packages would each move or duplicate it.
- **Do:** move that method to a new `ConfigurationParameterQueries` class in `Defra.Imports.Dataverse.Queries`, update the inspection services that call it, and register the class for both heads. Keep its behaviour identical.
- **Check:** compare it with `ConfigurationParameterRepository` and record any difference (matching, ordering, missing-key behaviour) in the log, so that later packages know whether they can use it unchanged.
- **Does not delete** `ConfigurationParameterRepository`; WP-99 does.
- This package is a recommendation of the plan, not an existing decision. If it is not wanted, lanes A, B and C must run one after another instead.

### WP-01: Autonumber activities

- **Entry points:** `Workflows/Autonumber/IncrementAutonumber.cs`, `DecrementAutonumber.cs`, `ResetAutonumber.cs`. Each is about 36 lines and calls `AutonumberRepository` directly; there is no business-logic class.
- **Existing tests:** `Workflows/Autonumber/IncrementAutonumberTests.cs`, `DecrementAutonumberTests.cs`, `ResetAutonumberTests.cs`.
- **Likely reuse:** `AutonumberCounters` (`Increment`, `Decrement`, `Set`) and `AutonumberQueries`, already registered for both heads by `AddInspectionRequirements`. Confirm that their reads and writes match the repository's before using them.
- **Does not delete** `AutonumberRepository`; WP-02 still uses it.

### WP-02: Random risk assessment

- **Entry point:** `Workflows/ImportApplication/RandomRiskAssessment.cs` (118 lines). It is the only activity on the legacy `WorkFlowActivityBase`, and the logic is in the activity itself.
- **Legacy dependencies:** `AutonumberRepository`, `ConfigurationParameterRepository`, `ImportApplicationRepository`, `ImportRiskLevelRepository`.
- **Existing tests:** none found. Characterisation tests must be written first.
- **Note:** the logic is random. Find out how the random source is obtained and keep it injectable in tests without changing production behaviour.
- **Deletes:** `AutonumberRepository`, `ImportApplicationRepository`, `ImportRiskLevelRepository`, their interfaces, and `WorkFlowActivityBase` if nothing else derives from it.

### WP-03: Place of origin counters

- **Entry points:** plug-ins `ImportApplication/ImporterNotificationCountManager.cs`, `PrimaryITAHCCountManager.cs` and `InspectionsSinceLastCheckCounterManager.cs`; CWA `Workflows/ImportApplication/DecrementPlaceOfOriginCounters.cs`.
- **Legacy logic:** `ImportApplication/CounterManagers/PrimaryImpoterNotificationCountManagerBusinessLogic.cs`, `PrimaryITAHCCountManagerBusinessLogic.cs`, `InspectionsSinceLastCheckCounterManagerBusinessLogic.cs` (75 to 83 lines each). The activity calls the repositories directly.
- **Existing tests:** none found. Characterisation tests must be written first.
- **Likely reuse:** `PlaceOfOriginCounters` and `PlaceOfOriginQueries`; `ConfigurationParameterQueries` from WP-00.
- **Note:** migrate the four entry points one after another within the package, because they extend the same target classes. These counters interact with the migrated inspection requirement logic at run time, so read the fourth log entry first.
- **Deletes:** the three business-logic classes and `PlaceOfOriginRepository` with its interface.

### WP-04: Devolved office

- **Entry points:** plug-ins `ImporterNotification/PopulateDevolvedOffice.cs` and `Itahc/PopulateDevolvedOffice.cs`. The two classes have the same name in different namespaces.
- **Legacy logic:** `Itahc/PopulateDevolvedOfficeBusinessLogic.cs` (78 lines), shared by both.
- **Existing tests:** `BusinessLogic/Itahc/PopulateDevolvedOfficeBusinessLogicTests.cs`.
- **Likely shape:** one application service with a handler per plug-in, as in the second log entry. `ConfigurationParameterQueries` from WP-00.
- **Tests:** shared logic, so step 7 applies. Choose either plug-in as the primary entry point; the two differ mainly in the table they act on.
- **Deletes:** the business-logic class and `PostcodeRegionRepository` with its interface.

### WP-05: Field mapping activities

- **Entry points:** `Workflows/ImportApplication/MapFieldsFromItahcToImportRecord.cs`, `MapFieldsFromNotificationToImportRecord.cs`, `Workflows/MatchRecord/PopulateImportRecordFromITAHC.cs`, `PopulateImportRecordFromImporterNotification.cs`.
- **Legacy logic:** `Utils/MapFieldsFromOneRecordToAnotherBusinessLogic.cs`, `GenericEntityMapper.cs`, `FieldMappingConfigParser.cs`, `WebResourceXMLRetriever.cs`, their interfaces, and `Utils/MatchXMLGenerators/MatchXMLGenerator.cs` (the two `MatchRecord` activities only).
- **Existing tests:** `BusinessLogic/Utils/GenericEntityMapperTests.cs`, `FieldMappingConfigParserTests.cs`. The activities themselves have none.
- **Tests:** shared logic, so step 7 applies. Write the mapping cases through one primary activity. The match XML cases belong only to the two `MatchRecord` activities, so one of those needs them as well.
- **Note:** the mapper is already generic and configuration-driven, which is what the repository standard asks of code. Move it with as little change as possible. It uses `RepositoryFactory`; replace that use and leave the deletion to WP-99.

### WP-06: FetchXML activities

- **Entry points:** `Workflows/MatchRecord/PotentialRelatedImportRecordSearch.cs`, `Workflows/Utils/CountRecordsByFetchXml.cs`.
- **Legacy logic:** `Utils/FetchService.cs`, `FetchTemplateParser.cs`, their interfaces; `Utils/NNRelationshipAssociator.cs` and its interface (the search activity only).
- **Existing tests:** none found for the activities.
- **Tests:** shared logic, so step 7 applies. Write the FetchXML template and query cases through one primary activity. The relationship association cases belong to the search activity alone and stay with it.
- **Note:** these activities take an `IFetchService` workflow extension that exists only so tests can substitute it. Replace that seam with test-specific composition; do not reproduce it.

### WP-07 to WP-16: Independent entry points

Each of these has its own logic and shares none with any other package.

| ID    | Entry point                                                                     | Legacy logic                                                                                                                                     | Existing tests                                                                                                                                              | Notes                                                                                                                    |
| ----- | ------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------ |
| WP-07 | Plug-in `ImportQuery/CloneProcessesImportQuery.cs`                              | `Import Query/AddNotesToCloneImportQuery.cs` (55 lines); `AnnotationsRepository`                                                                 | None found                                                                                                                                                  | Deletes `AnnotationsRepository` and its interface.                                                                       |
| WP-08 | Plug-in `ImporterNotification/PopulateCountriesOfTransit.cs`                    | `ImporterNotification/PopulateCountriesOfTransitBusinessLogic.cs` (111 lines)                                                                    | None found                                                                                                                                                  | Same business area as WP-15 but separate code.                                                                           |
| WP-09 | Plug-in `ImporterNotification/PopulateImpType.cs`                               | `ImporterNotification/PopulateImpTypeBusinessLogic.cs` (51 lines)                                                                                | `BusinessLogic/ImporterNotification/PopulateImpTypeBusinessLogicTests.cs`                                                                                   | Uses `RepositoryFactory`.                                                                                                |
| WP-10 | Plug-in `Itahc/PopulateReplacesAndReplacedBy.cs`                                | `Itahc/PopulateReplacesAndReplacedByBusinessLogic.cs` (57 lines)                                                                                 | `BusinessLogic/Itahc/PopulateReplacesAndReplacedByBusinessLogicTests.cs`                                                                                    | Uses `RepositoryFactory`.                                                                                                |
| WP-11 | Plug-in `ImporterNotification/PopulateIdentificationFormatJson.cs`              | `ImporterNotification/PopulateJSONTextFields.cs` (212 lines) and `ImporterNotification/JsonFormatterClassObjects/IdentificationOfAnimalsObjects` | `BusinessLogic/ImporterNotification/FormatCommodityComplementAndIdentificationJsonTests.cs`                                                                 | Confirm which package owns `ImporterNotification/JsonFormatterClassObjects/CommodityComplementObjects` before moving it. |
| WP-12 | Plug-in `Itahc/PopulateIntegrationFormattedValues.cs`                           | `Itahc/PopulateFormattedJSONTextFields.cs` (140 lines) and `Itahc/JsonFormatterClassObjects`                                                     | `BusinessLogic/Itahc/PopulateFormattedJSONTextFieldsTests.cs`                                                                                               |                                                                                                                          |
| WP-13 | CWA `Workflows/ImporterNotification/UpsertImporterNotification.cs`              | `ImporterNotification/ProcessINSASBMessage.cs` (944 lines) and the 35 classes in `ImporterNotification/JsonFormatterClassObjects/INSObject`      | `BusinessLogic/ImporterNotification/ProcessINSASBMessageTests.cs`, `INSObjectTests.cs`, `Workflows/ImporterNotification/UpsertImporterNotificationTests.cs` | The largest package. Plan it as several commits.                                                                         |
| WP-14 | CWA `Workflows/ImportApplication/AutomatedRiskLevelAssignment.cs` (106 lines)   | In the activity; uses `CrmRepository`                                                                                                            | `Workflows/ImportApplication/AutomatedRiskLevelAssignmentTests.cs`                                                                                          |                                                                                                                          |
| WP-15 | CWA `Workflows/ImportApplication/PopulateCountriesOfTransitFromNotification.cs` | `ImportApplication/PopulateCountriesOfTransitFromNotificationBusinessLogic.cs` (85 lines)                                                        | `BusinessLogic/ImportApplication/PopulateCountriesOfTransitFromNotificationBusinessLogicTests.cs`                                                           | Same business area as WP-08 but separate code.                                                                           |
| WP-16 | CWA `Workflows/Utils/AssociateImportRecordToMatchRecord.cs` (50 lines)          | In the activity                                                                                                                                  | None found                                                                                                                                                  | The smallest package; a good first one for a new agent.                                                                  |

WP-08 and WP-15 both populate countries of transit. They can be migrated in parallel as they stand. If one shared service is wanted for both, run them one after the other and record that decision here first.

### WP-99: Retire the legacy plumbing

- **When:** after every other package is done.
- **Do:** delete `BusinessLogic/Plugin.cs`, `BusinessLogic/WorkflowActivity.cs`, `Workflows/WorkflowActivity.cs`, `RepositoryFactory`, `CrmRepository`, `ConfigurationParameterRepository`, the remaining repository interfaces and `CrmPluginRegistrationAttribute`, each only once a search shows no remaining reference. Remove the `Defra.Imports.BusinessLogic` and `Defra.Imports.Repositories` shared projects if they are then empty, including their imports in both heads and `Container`.
- **Then:** update the ADR's status section and consequences, which currently say two patterns coexist.

# Part 2: Log of completed migrations

Every migration below is proven by unit tests only. None has been validated in a live Dataverse environment.

| Migration | Components                                                                                |
| --------- | ----------------------------------------------------------------------------------------- |
| 1         | `PopulateAnimalNumber`                                                                    |
| 2         | `FlagRecordOnWatchList`, `FlagRecordOnWatchListNotification`                              |
| 3         | `AssociateWatchFlagsFromNotification`, `AssociateWatchFlagsFromPrimaryItahc`              |
| 4         | `DetermineInspectionRequirement` (plug-in and CWA), `InspectionPlaceOfOriginChange` (CWA) |
| 5         | `AssociateImportRecordToMatchRecord` (CWA), work package WP-16                            |
| 6         | `PopulateImpType`, work package WP-09                                                     |
| 7         | `ConfigurationParameterQueries`, work package WP-00                                       |

## 1. `PopulateAnimalNumber`

The first existing plug-in, `Defra.Imports.Plugins.ParameterSetKeyDataPair.PopulateAnimalNumber`, now follows the pattern.

- **Entry point identity:** the class name, namespace and assembly are unchanged, so the two registered steps (post-operation, synchronous `Create` and `Update` of `defraimp_parametersetkeydatapair`, with the `PreImage` on `Update`) need no re-registration. The `[CrmPluginRegistration]` attributes were removed in line with "Configure steps and images with the Plug-in Registration Tool, never code attributes". They were not read by any tool and had drifted from the solution metadata (execution order and the `Create` filtering attribute).
- **Layers:** the entry point stays `PopulateAnimalNumber` and keeps its handler name, `PopulateAnimalNumberHandler`, which sits beside it, but the work is generic. The handler projects the key data pair with the `ToApplyCommodityComplementKeyDataContext` extension method (`ParameterSetKeyDataPairExtensions`, in `Defra.Imports.Dataverse.Extensions`) onto a small immutable context (`ApplyCommodityComplementKeyDataContext`, in `Defra.Imports.Dataverse.Projections`) holding the key, the value and the importer notification and parameter set identifiers (with the parameter set name, if the reference carried one), and passes it to `ICommodityComplementKeyDataApplier.Apply` (`Defra.Imports.Application.CommodityComplements`). The applier owns the business rule, the explicit `Update` and the map of understood keys (`number_animal` to `defraimp_numberofanimals`). `CommodityComplementQueries` (`Defra.Imports.Dataverse.Queries`) holds the two early-bound LINQ queries that replaced the `QueryExpression` and `Retrieve` calls. The handler owns the `Update` pre-image merge, because it is a host concern. The key name is `KeyDataPairKeys.NumberOfAnimals` in `Application.Constants`.
- **Shared plug-in constants:** message names, stages, modes and the `Target` parameter name live in `Defra.Imports.Infrastructure.Plugins` (`PluginMessages`, `PluginStages`, `PluginModes`, `PluginInputParameters`) rather than as private constants in each handler.
- **Shared logging moved:** `ILogWriter`, `Severity` and `TracingServiceLogWriter` moved from `Defra.Imports.BusinessLogic.Logging` to `Defra.Imports.Infrastructure.Logging` and all unmigrated consumers were updated. `TimestampedTracingLogWriter` is a single-constructor subclass that the container can resolve and that timestamps messages as the legacy `Plugin` base class did. The unused `ConsoleLogWriter` and the legacy `AddSpeciesAnimalNumbers` were deleted.
- **Behaviour preserved:** the catch-and-continue contract for failures after the step contract is validated (each is traced as an error and swallowed), the warning messages, the unconditional `Update` and the use of the first pre-image whatever its name. Each is flagged with a code comment for investigation. The handler validates the registered step contract (entity, stage, mode, message, `Target`) before the catch and fails loudly with `InvalidOperationException`, surfaced as `InvalidPluginExecutionException`. This is an approved change in behaviour for a misconfigured registration only.
- **Items for later investigation (preserved, commented in code):** swallowing service faults inside a transaction, the unconditional `Update`, the first-match lookup with no `TopCount`, a pre-image overlay that nulls `defraimp_data` when the `Target` omits it, and use of the first pre-image whatever its name. The warning tag changed from `AddSpeciesAnimalNumbers` to `CommodityComplementKeyDataApplier` and the warning texts are now key-neutral (for example "Cannot apply key data pair 'number_animal' - …"); both are trace-only changes.

## 2. `FlagRecordOnWatchList` and `FlagRecordOnWatchListNotification`

The two plug-ins that flag a new ITAHC or importer notification on the active watch lists now follow the pattern.

- **Entry point identity:** `Defra.Imports.Plugins.Itahc.FlagRecordOnWatchList` and `Defra.Imports.Plugins.ImporterNotification.FlagRecordOnWatchListNotification` keep their names, namespaces and assembly, so the two registered steps (post-operation, synchronous `Create` of `defraimp_itahc` and `defraimp_importernotification`, filtering on the entity's own ID, no images) need no re-registration. The `[CrmPluginRegistration]` attributes were removed; they agreed with the solution metadata.
- **Layers:** each plug-in has a handler beside it (`FlagRecordOnWatchListHandler`, `FlagRecordOnWatchListNotificationHandler`) that validates the step contract, copies the `Target` with `ToEntity` and projects it with the `ToCreateWatchFlagsContext` extension method (`ItahcExtensions` and `ImporterNotificationExtensions`, one class per typed entity in `Defra.Imports.Dataverse.Extensions`) onto a small immutable context (`CreateItahcWatchFlagsContext`, `CreateNotificationWatchFlagsContext`, in `Defra.Imports.Dataverse.Projections`), which it passes to `IWatchFlagCreator` (`Defra.Imports.Application.WatchLists`). The extensions and contexts are in `Dataverse` rather than `Application` so that any future query class can reuse the projections without `Dataverse` depending on `Application`. The contexts hold only what the use case reads: a reference to the record, its name and the economic operator names. `WatchFlagCreator` owns the rules: the map from watch type to watch list lookup, the check order and the explicit `Create` of each `defraimp_watchflag`. `WatchFlagQueries` (`Defra.Imports.Dataverse.Queries`) holds the two early-bound LINQ queries that replaced the repository `Find` and the `QueryExpression`; `FindEconomicOperatorId` takes the watch type and selects the matching operator table, so no table or attribute name is held outside the generated model.
- **Contexts instead of entities:** a use case that needs only a handful of attributes takes a context rather than the whole typed entity, so its inputs are explicit and it cannot read or depend on attributes the handler did not intend to supply. The projection copies values, so the service cannot mutate the `Target`, and nothing forces a re-read. A `Create` `Target` holds only the attributes that were supplied, so a projected attribute that was not supplied reads as null, exactly as the legacy code read it; the projections do not validate that attributes are present. The pattern guide records this under "Projections and queries".
- **Deleted:** `FlagRecordsOnWatchListBase`, `FlagRecordParams`, `FlagRecordOnWatchListBusinessLogic`, `FlagRecordsOnWatchListNotificationBusinessLogic`, their `.projitems` entries and their two test classes (all five cases were ported).
- **Behaviour preserved:** the date filter, the single watch list read (made even when no identifier is given), the check order, interleaved reads and creates, one flag at most per identifier, the flag name built from the Target's name, and no catch.
- **Step-contract validation:** each handler validates the entity, stage (post-operation), mode (synchronous), message (`Create`) and `Target` and fails loudly with `InvalidOperationException`, surfaced as `InvalidPluginExecutionException`. This changes behaviour for a misconfigured registration only. Separately, `PluginBase` wraps any other failure in an `InvalidPluginExecutionException` (the legacy base let the raw exception escape), and the unused legacy trace writer is no longer created.
- **Items for later investigation (preserved, commented in code):** `DateTime.Now` (server local time, not UTC); no paging of the watch list read; the economic operator lookup has no ordering, so only the first operator with a name is checked; only the first matching watch list is flagged; no guard against duplicate flags; the flag name is "`<watch list> - `" when the `Target` omits `defraimp_name`.

## 3. `AssociateWatchFlagsFromNotification` and `AssociateWatchFlagsFromPrimaryItahc`

The two plug-ins that associate an import application with the watch flags of its primary importer notification or primary ITAHC now follow the pattern.

- **Entry point identity:** `Defra.Imports.Plugins.ImportApplication.AssociateWatchFlagsFromNotification` and `Defra.Imports.Plugins.ImportApplication.AssociateWatchFlagsFromPrimaryItahc` keep their names, namespaces and assembly, so the four registered steps (post-operation, synchronous `Create` of `defraimp_importapplication` filtering on `defraimp_importapplicationid`, and `Update` filtering on `defraimp_primaryimporternotificationid` or `defraimp_primaryitahcid`, no images) need no re-registration. The `[CrmPluginRegistration]` attributes were removed; they agreed with the solution metadata.
- **Layers:** each plug-in has a handler beside it (`AssociateWatchFlagsFromNotificationHandler`, `AssociateWatchFlagsFromPrimaryItahcHandler`) that validates the step contract, copies the `Target` with `ToEntity` and projects it with the `ToAssociateNotificationWatchFlagsContext` or `ToAssociateItahcWatchFlagsContext` extension method (`ImportApplicationExtensions`, in `Defra.Imports.Dataverse.Extensions`) onto a small immutable context (`AssociateNotificationWatchFlagsContext`, `AssociateItahcWatchFlagsContext`, in `Defra.Imports.Dataverse.Projections`) holding the import application ID and the primary record ID, if any. The handler owns the host rule that a `Create` without a primary record does nothing, so no read is made; an `Update` always calls the service. It passes the context to `IWatchFlagAssociator` (`Defra.Imports.Application.WatchLists`), which owns the use case: clear the link on the import application's watch flags that have the plug-in's lookup, then, if there is a primary record, link its watch flags that are not already linked, with an explicit `Update` for each. `WatchFlagQueries` gained four early-bound LINQ queries that replaced the repository `Find` calls and the string lookup name.
- **Deleted:** `AssociateWatchFlagsBase`, `AssociateWatchFlagsFromPrimaryItahcBusinessLogic`, `AssociateWatchFlagsFromPrimaryNotificationBusinessLogic`, their `.projitems` entries and their two test classes (all four cases were ported).
- **Behaviour preserved:** the order of reads and writes (read the linked flags, clear each, then read the primary record's flags and link each), the read of the linked flags even on a `Create`, the update payload (the watch flag ID and the import application lookup only), the condition for linking (the flag has no import application or a different one), unpaged reads, and no catch.
- **Step-contract validation:** each handler validates the entity, stage (post-operation), mode (synchronous), message (`Create` or `Update`, ignoring case) and `Target`, and fails loudly with `InvalidOperationException`, surfaced as `InvalidPluginExecutionException`. This changes behaviour for a misconfigured registration only: the legacy plug-in did nothing for any other message and did not check the entity, stage or mode. Separately, `PluginBase` wraps any other failure in an `InvalidPluginExecutionException` (the legacy base let the raw exception escape), and the unused legacy trace writer is no longer created.
- **Items for later investigation (preserved, commented in code):** a watch flag that stays linked is cleared and then linked again, so it is updated twice, which triggers downstream plug-ins, flows and audit; neither read is paged, so only the first page that Dataverse returns is used; a watch flag of the primary record that is linked to a different import application is moved to this one.

## 4. `DetermineInspectionRequirement`, `Workflows.DetermineInspectionRequirement` and `InspectionPlaceOfOriginChange`

The plug-in that determines the inspection requirement of an import application, and the two custom workflow activities that run the same logic, now follow the pattern. They were migrated together because they shared about 2,000 lines of legacy code, which was then deleted. The user approved extending the plug-in migration to the two activities for that reason.

- **Entry point identity:** `Defra.Imports.Plugins.ImportApplication.DetermineInspectionRequirement`, `Defra.Imports.Workflows.ImportApplication.DetermineInspectionRequirement` and `Defra.Imports.Workflows.ImportApplication.InspectionPlaceOfOriginChange` keep their names, namespaces and assembly. The three plug-in steps (synchronous `Update` post-operation filtering on `defraimp_primaryitahcid`, `defraimp_importrisklevelid`, `defraimp_placeoforiginid` and `defraimp_primaryimporternotificationid`, with `PreImage` and `PostImage` on the `Target`; `SetState` post-operation with both images on the `EntityMoniker`; `Delete` pre-operation with the `PreImage`) need no re-registration, and the activities keep their `Import Application` argument (required, referring to `defraimp_importapplication`). The `[CrmPluginRegistration]` attributes were removed; the plug-in's agreed with the solution metadata, and the activities' registration lives in the solution's plug-in assembly data.
- **Layers:** `DetermineInspectionRequirementHandler` (plug-in) validates the step, projects the images with `ImportApplicationExtensions.ToInspectionContext` onto an immutable `InspectionImportApplicationContext` (`Defra.Imports.Dataverse.Projections`) and makes one call to `IInspectionRequirementDeterminer.Determine`. Each activity has a handler beside it that passes the argument's identifier to `DetermineForImportApplication` or to `IInspectionPlaceOfOriginChanger.ChangePlaceOfOrigin`, which retrieve the import application with the same columns as before. `Defra.Imports.Application.InspectionRequirements` owns the use cases and their rules: `InspectionRequirementDeterminer` and `InspectionPlaceOfOriginChanger`; the risk level strategies (`P1`, `P2`, `P3`, `Tb` and `Unknown` `InspectionStrategy`, chosen by `InspectionStrategyFactory`); the counter managers (`AutonumberRiskCounterManager`, `OnlyGlobalCounterRiskCounterManager` and `PlaceOfOriginRiskCounterManager`, chosen by `RiskCounterManagerFactory`); and the writes (`AutonumberCounters`, `PlaceOfOriginCounters`, `InspectionRequirementUpdater` and `ImportRiskCounterAuditor`, each an explicit `Update` or `Create`). `InspectionQueries`, `AutonumberQueries` and `PlaceOfOriginQueries` (`Defra.Imports.Dataverse.Queries`) hold the early-bound LINQ queries that replaced the repository and `QueryExpression` calls. The counter manager's change event was replaced by a direct call to the auditor, which is equivalent because every manager had exactly one subscriber. The counter and risk level names moved to `InspectionConstants` (`Defra.Imports.Application.Constants`), with the names changed to PascalCase for StyleCop; the one other user, an integration test, was updated.
- **Contexts:** one context serves both use cases, because the place of origin change reads a subset of the same values. A working `InspectionRecord` wraps it and tracks the "counted" flag that the counter managers change, so the context itself is never modified. The legacy code changed the shared image entity.
- **Shared logging:** the workflow root registers `UntimestampedTracingLogWriter` (`Defra.Imports.Infrastructure.Logging`) as `ILogWriter`, because the legacy workflow base wrote trace messages without timestamps. The plug-in root keeps the timestamped writer.
- **Constants:** `PluginMessages.SetState`, `PluginMessages.Delete` and `PluginInputParameters.EntityMoniker` were added and pinned in `PluginConstantsTests`. The image names `PreImage` and `PostImage` are registration-specific, so they stay private to the handler.
- **Deleted:** `DetermineInspectionRequirementBusinessLogic`, `InspectionPlaceOfOriginChangeBusinessLogic`, `CommodityHelper`, `InspectionRequirement`, the five `DetermineInspection` strategies and their factory, `DetermineInspectionContext`, the risk level counter managers, auditor and counter transaction detail types, and `ImportApplicationConstants`, with their `.projitems` entries and their eight test files (the orchestration test class had no active cases; every active case of the others was ported, and the skipped cases were rewritten as running tests). The autonumber, place of origin and configuration parameter repositories remain, because other unmigrated code uses them.
- **Behaviour preserved:** the order of reads and writes, including the reads made when a counter manager is created (the risk level name twice, the gold/bronze rules, the autonumbers and the place of origin) whether or not the manager is used; every counter update and counter history record; the outcome payload (including the declined reason and the original values) written even when unchanged; the log messages and the `DetermineInspectionLogic` tag; the use of the risk level name from the post-image and a read by identifier for the pre-image; the creation branch, which only the workflow activity reaches; the columns that each activity retrieves; and no catch anywhere.
- **Step-contract validation:** the plug-in handler validates the entity, mode (synchronous), message (`Update`, `SetState` or `Delete`, ignoring case), stage (post-operation for `Update` and `SetState`, pre-operation for `Delete`), the `Target` (an entity for `Update`, a reference for `Delete`) or `EntityMoniker` (a reference), and the images (`PreImage` always, `PostImage` except for `Delete`). It fails loudly with `InvalidOperationException`, surfaced as `InvalidPluginExecutionException`. This changes behaviour for a misconfigured registration only: the legacy plug-in treated a missing `PostImage` as a deletion. The activity handlers add no validation. Separately, `PluginBase` wraps any other plug-in failure in an `InvalidPluginExecutionException` (the legacy base let the raw exception escape), and the unused legacy trace writer is no longer created. The workflow activities now follow `WorkflowActivityBase`, so failures are traced and rethrown unchanged.
- **Items for later investigation (preserved, commented in code):** `DetermineInspectionRequirement` (activity) and `InspectionPlaceOfOriginChange` retrieve columns that omit the import application type, so the strategies treat the record as having no certificate and write nothing for P1, P2, P3 and TB; references are compared by object when the place of origin is checked for a change, so an unchanged place counts as changed; deactivation and deletion fail when the record had no risk level, because there is no counter manager; a missing coverage rule, place of origin, configuration parameter or autonumber fails with a null reference, or a parsing error for the TRACES setting; the decrement of an autonumber counter records the quota counter's values in its history; taking a quota flags the record as counted, and setting a place of origin's quota sets its application counter; the catch of `NullReferenceException` in the gold/bronze check cannot catch the `TargetInvocationException` that the query provider throws; lookups of autonumbers, coverage rules and gold/bronze rules take the first match with no ordering; and counters and flags are updated unconditionally, which triggers downstream plug-ins, flows and audit. Culture-sensitive `ToLower` calls on risk level names became `ToLowerInvariant`, which does not change the result for the ASCII names in use.

## 5. `AssociateImportRecordToMatchRecord` (WP-16, the pilot)

The custom workflow activity that associates an import record with a match record now follows the pattern. It was the pilot for the migration procedure and the shared test support.

- **Entry point identity:** `Defra.Imports.Workflows.Utils.AssociateImportRecordToMatchRecord` keeps its name, namespace and assembly. The three arguments keep their property names (`RelationshipName`, `MatchRecord`, `ImportRecord`), types, display names, required flags and reference targets, so the `MatchRecord-CreateImportRecordfromITAHC` workflow, which binds them by property name, needs no reconfiguration. The `[CrmPluginRegistration]` attribute was deleted: it belongs to the legacy spkl tool, which is no longer used, and it disagreed with the solution metadata (it named the group `Defra.Imports.Utils`; the solution registers the type under `Defra.Imports.Workflows (1.0.0.0)`). The class is now sealed.
- **Layers:** `AssociateImportRecordToMatchRecordHandler` sits beside the activity, checks the three arguments in the legacy order and makes the single `Associate` request itself. There is no application service, query class, projection or context: nothing is read and there is no business rule, so a service would only wrap one call. The handler is registered in `WorkflowCompositionRoot`.
- **Deleted:** nothing. The logic lived in the activity, so it was replaced in place. `Workflows/WorkflowActivity.cs` and the `BusinessLogic` argument extension remain, because other activities use them.
- **Behaviour preserved:** one `Associate` on the import record's table and identifier, with the relationship named by the argument (no entity role) and the match record as the only related record; the executing user's service; no reads, no other writes and no outputs; the check order, with an empty relationship name failing with `ArgumentNullException` naming `RelationshipName`; and no catch, so a service fault reaches the caller unchanged.
- **Characterisation tests:** 12 test methods, 19 cases, written through `WorkflowInvoker` and run against the legacy activity before the migration. After the migration the same 19 passed with no change to any assertion or set-up. Once verified, 3 methods (4 cases) that pinned suspected defects or incidental detail were deleted (tables not checked, relationship name not trimmed), and three assertions that over-specified (the entity role, the exact exception type and parameter name for an empty name, and no other factory calls) were relaxed. 9 methods, 15 cases remain. The migration added 4 cases: 3 handler constructor checks and 1 composition root resolution test.
- **Step-contract validation:** none applies to an activity. The differences from the legacy base are in the host contract only: a host that supplies no workflow context, tracing service or organisation service now fails with `InvalidOperationException` where the legacy base failed with `NullReferenceException`, and the base now traces `Completed workflow handler ...` or the failure, which the legacy base did not. Neither is exercised by a unit test and neither can arise in Dataverse.
- **Items for later investigation (preserved, commented in code):** neither reference is checked against the tables that the relationship joins, so the reference targets are designer hints only; the relationship is named without an entity role, so a self-referential relationship takes the platform default; nothing checks whether the records are already associated, so a repeat may fault in Dataverse (not verified); the first argument is displayed as "Relationship Logical Name" but `Associate` needs the schema name; and an empty relationship name passes the workflow runtime's required check and fails only when the activity runs. The legacy summary on `RelationshipName` described FetchXML filters and was wrong; it is corrected.
- **Pilot findings:** see "Test support" under "Test tiers" and the procedure steps that were clarified (1, 2, 3, 5, 6, 8 and 9).

## 6. `PopulateImpType` (WP-09)

The plug-in that sets the imp type lookup of an importer notification from the imp type code it holds now follows the pattern. It was the first plug-in migrated from a legacy `Plugin` subclass under the work package procedure, so it also confirmed and fixed the plug-in side of the shared test support.

- **Entry point identity:** `Defra.Imports.Plugins.ImporterNotification.PopulateImpType` keeps its name, namespace and assembly, so the two registered steps need no re-registration. The solution registers both as pre-operation, synchronous steps on `defraimp_importernotification` with no images: `Create` filtering on `defraimp_importernotificationid` and `Update` filtering on `defraimp_imptype`. The `[CrmPluginRegistration]` attributes agreed with the solution metadata and were deleted; the class is now sealed.
- **Layers:** `PopulateImpTypeHandler` sits beside the plug-in, validates the step contract, reads the code from the `Target` and calls `IImpTypeResolver.Resolve` (`Defra.Imports.Application.ImpTypes`). The resolver owns the one rule (a null code is not looked up) and returns an `EntityReference` or null; `ImpTypeQueries.FindImpTypeId` (`Defra.Imports.Dataverse.Queries`) holds the early-bound LINQ query that replaced the generic repository read. The handler sets the lookup on the pre-operation `Target` itself, because that is how the change is persisted: Dataverse saves the `Target` with the operation and no `Update` is issued. There is no projection type, because the use case needs one string. The registrations are in `PluginCompositionRoot`, not in a shared extension method, because only the plug-in head uses them.
- **Deleted:** `PopulateImpTypeBusinessLogic`, its `.projitems` entry and its test class (3 cases, all covered by the entry-point tests). `RepositoryFactory` and the generic repository remain, because other unmigrated code uses them. No repository was assigned to this package.
- **Behaviour preserved:** no read when the code is null; one read, by code, of the imp type identifier only, with no ordering or limit; the lookup set from the first match returned, replacing any existing value; the lookup and every other attribute of the `Target` left alone when there is no code or no match; no write other than the `Target`; and no catch, so a read failure reaches the caller. The lookup is set on a late-bound `Target` as well as an early-bound one, because `ToEntity` shares the attributes of its source and the handler sets the attribute directly.
- **Characterisation tests:** 13 methods, 14 cases, written through `IPlugin.Execute` and run against the legacy plug-in before the migration, which needed the test support change in "Test support". After the migration the same 14 passed with no change to any assertion or set-up: `ReturnsRecords` now answers a legacy read and a LINQ read alike. Once verified, 2 methods (2 cases) that pinned a suspected defect or incidental detail were deleted (the first of several matching imp types is used; an empty code is still queried), together with a query test that pinned the absence of `Take(1)`. The remaining 11 methods, 12 cases, stay at the entry point. The migration added 3 entry-point cases for the step contract, 15 handler cases, 5 query cases, 4 resolver cases and 2 composition root cases.
- **Step-contract validation:** the handler validates the entity, stage (pre-operation), mode (synchronous), message (`Create` or `Update`, ignoring case) and `Target`, and fails loudly with `InvalidOperationException`, surfaced as `InvalidPluginExecutionException`. This changes behaviour for a misconfigured registration only: the legacy plug-in ran in any step and its behaviour with no `Target` was not characterised. Separately, `PluginBase` wraps any other failure in an `InvalidPluginExecutionException` (the legacy base let the raw exception escape), and the unused legacy trace writer is no longer created. The read-failure test searches the exception text, so it passes for both.
- **Items for later investigation (preserved, commented in code where there is a place):** a missing or unmatched code leaves any existing lookup as it is, so clearing or correcting the code on an `Update` can leave a stale imp type; the lookup is not ordered or limited, so a duplicated code resolves arbitrarily, and the whole result is read to use the first row; it does not filter on the state of the imp type, so an inactive one can match; an empty code is queried, and only null counts as no code; the code is matched with the Dataverse collation, which is not verified here; and **the service identity differs**: the legacy base asks the factory for a service with `Guid.Empty`, whereas `PluginBase` asks for one for the executing user (`IPluginExecutionContext.UserId`). The reads of imp types therefore run as the executing user, and if `Guid.Empty` runs as another identity in Dataverse, a user without read access to imp types could now fail. Neither identity was observed in an environment, and the ADR does not record the difference, so it needs a decision and validation in Dataverse. Every earlier plug-in migration has the same difference.

## 7. `ConfigurationParameterQueries` (WP-00)

The configuration parameter query that lived in `InspectionQueries` now has a shared home, so that WP-02, WP-03 and WP-04 can use it without moving or duplicating it. No entry point changed.

- **Entry point identity:** none changed. The only entry point that reaches the query is the `DetermineInspectionRequirement` plug-in, and its registration, arguments and behaviour are untouched.
- **Layers:** `ConfigurationParameterQueries.GetConfigurationParameterValue` (`Defra.Imports.Dataverse.Queries`) holds the early-bound LINQ query, moved unchanged from `InspectionQueries`. `InspectionStrategy` and its five subclasses take it as a new second constructor argument (`InspectionStrategyFactory` passes it on) and read the TRACES setting through it. `InspectionRequirementRegistrations.AddInspectionRequirements` registers it, so both heads have it; no change to either composition root was needed. The class sets `MergeOption.NoTracking` on its own context, as the other query classes do.
- **Deleted:** `InspectionQueries.GetConfigurationParameterValue`. `ConfigurationParameterRepository` remains, because WP-02, WP-03 and WP-04 still use it; WP-99 deletes it.
- **Comparison with `ConfigurationParameterRepository`:** the two are equivalent for the one method that every later package uses, `GetConfigurationParameterValueByKey`.
  - Matching: both filter on `defraexp_Key` with equality, so the case rules are those of Dataverse.
  - Ordering and limit: neither orders or limits. `FirstOrDefault` is evaluated on the client, so every match is read and the first returned is used.
  - Missing key or a parameter with no value: both return null. Neither guards against a null key.
  - Columns: the repository also retrieves the record identifier, which Dataverse returns whatever the column set. The new query retrieves the value only.
  - Tracking: the repository uses the context it is given as it stands. The new class stops tracking on its own context, which is correct for a read-only query but is a difference if a later package passes it a context that it also uses to write.
  - Not carried over: `GetConfigurationParameterByName` (by `defraexp_name`, returning key and value). Nothing calls it, so it goes with the repository in WP-99.
  - Conclusion: later packages can use `ConfigurationParameterQueries` unchanged. Every legacy caller reads by key.
- **Behaviour preserved:** the TRACES setting is read once when the strategy finds a certificate, and twice when the primary ITAHC is missing or TRACES is disabled (the second read is in `MissingCertificateError`); the query filters on the key only; and the failures that follow a missing, empty or non-Boolean setting are unchanged.
- **Characterisation tests:** 6 methods, 6 cases, added to `DetermineInspectionRequirementTests` and run through `IPlugin.Execute` against the code before the move: the setting is read once when enabled, only the TRACES key is used when another parameter is disabled, a disabled setting records "TRACES is disabled" after two reads, and a missing setting, a setting with no value and a non-Boolean setting each fail with a parsing error and write nothing. After the migration the same cases passed with no change to any assertion or set-up. Once verified, the last three (the suspected defects, which also pinned exception types) were deleted. The remaining 3 stay at the entry point. The activities cannot reach this read, because their column set omits the import application type.
- **Other test changes:** the four cases of `InspectionQueriesTests` for the query moved to the new `ConfigurationParameterQueriesTests`, which has one more case for the constructor. The five strategy test classes pass the new argument and each gained a null-argument case. Two composition root cases resolve the new class for each head. `Support/InspectionServices` builds the new class and passes it to the strategy factory; this was unavoidable, because it mirrors the production wiring, and it adds nothing that other packages need.
- **Step-contract validation:** none changed. The migration adds no handler and alters no step contract.
- **Items for later investigation (preserved, commented in code):** parsing the TRACES setting fails if it is missing, empty or not a Boolean, and the value is read again for the outcome (both from earlier migrations); the query is unordered and unlimited, so a duplicated key resolves arbitrarily.

## Changes to the scaffold after the migrations (2026-11-19)

These changes followed a review of the pattern. None alters the behaviour of a migrated component.

- **Illustrative example removed.** The watch list initialisation example (a plug-in, a CWA, their handlers, `IWatchListInitialiser`, `WatchListQueries` and `WatchListInitialisationContext`), its registrations and its tests were deleted, because the migrated components now serve as the reference. No step or activity registration referred to it. `EntityExtensions` was kept, because `PopulateAnimalNumberHandler` uses it.
- **Activity binding moved into the base class.** `WorkflowActivityBase<THandler>` now registers the activity under its concrete type itself, through a new `PluginContainer.Register(Type, object)` overload. The `RegisterActivity` override was removed from `DetermineInspectionRequirement` and `InspectionPlaceOfOriginChange`.
- **Shared inspection registrations.** `InspectionRequirementRegistrations.AddInspectionRequirements` (`Defra.Imports.Application.InspectionRequirements`) registers the inspection services and queries for both heads. As a result the plug-in root now also registers `IInspectionPlaceOfOriginChanger`, which no plug-in handler requests.
