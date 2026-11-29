# Review of automated checks and repeated work

Review date: 2026-11-28.
Work: [issue #290](https://github.com/azabluda/InfoCarrier.Core/issues/290).

GitHub Actions runs the repository's automated checks.
A workflow is a set of jobs, such as building the code and running tests.
A runner is the computer that runs a job.
A required check must pass before GitHub allows a merge, unless an administrator bypasses the rule.

This review covers all workflows.
It records findings and proposed changes.
It does not change a workflow or repository setting.
The measurements describe the setup before implementation. The implementation status appears at the end.

## What the review found

Start by cancelling old pull-request builds when a newer change needs testing.
This is the smallest proposed change with a measured opportunity to save time.

For example, you push a change and the tests start.
You then push a correction while those tests are still running.
Build & Test currently continues testing both versions.
Cancelling the older run would let GitHub stop work that the newer run replaces.

The other findings are:

- Coverage runs the complete test suites again to measure which product code the tests execute.
  This repeated work used 1,596.6 runner minutes during the review period.
  Some work would remain after combining the runs, so that number is not a savings estimate.
- Fast gate passed all 80 automatic builds.
  It did not catch a failure earlier in this sample.
  It still performs checks that the complete test suites do not perform.
- The documentation link check found a broken heading link while the site build passed.
  These checks detect different problems.
- Release says it runs the same checks as Build & Test.
  Its commands omit Cosmos tests and several other checks.
  This difference needs a separate decision before changing release validation.

The proposed changes appear below in recommended order.
The workflow descriptions and measurement details follow them.

## 1. Cancel old pull-request builds

Give each pull request its own Build & Test cancellation group.
When a new run starts for that request, cancel its older run.
Use a separate group name for each workflow.
This prevents a build from cancelling a coverage run by accident.

Keep the functional tests and Cosmos tests running on separate computers at the same time.
Keep their required check names.
Apply the new cancellation rule only to pull requests.
Leave pushes, release-branch runs, manual runs, and merge-queue runs independent.

For example, [build 43697841012](https://github.com/azabluda/InfoCarrier.Core/actions/runs/43697841012)
was still running when [build 43697992390](https://github.com/azabluda/InfoCarrier.Core/actions/runs/43697992390) started.
The estimate assigns 1,270 runner seconds of avoidable work to the older build.

Across the 68 pull-request builds, 32 older runs continued after a newer run started.
Stopping them immediately could have avoided up to 21,125 seconds, or 352.1 runner minutes.
Actual savings would be smaller because cancellation takes time.

This change needs a small workflow edit and a check with two rapid updates to one pull request.
Also check that another pull request continues running independently.
The final version must still complete every required check.

You lose complete results for the older versions.
The final version keeps the complete test run.
A single build with no later update costs the same as before.

GitHub supports conditional cancellation and separate groups for each workflow.
See the [concurrency documentation](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/control-workflow-concurrency).

## 2. Keep Fast gate's separate checks and remove repeated smoke tests

A smoke test checks a small set of common operations.
Fast gate runs two smoke-test steps that the complete functional suite also runs.

Those two steps used 4,019 seconds across 80 builds, about 67.0 runner minutes.
Removing them could make Fast gate finish about 50 seconds earlier in each run.
The complete functional suite would still run those tests.

The cost is losing a possible early warning.
For example, a smoke test could fail while the complete suite is still running.
No Fast gate failure occurred in this sample, so the review cannot measure that benefit.

Keep the other Fast gate work:

| Check | Why it must remain |
|---|---|
| Complete solution build | Builds samples and tools as well as product and test projects. Compiler warnings cause failure. |
| Wire compatibility | Checks that changes to messages preserve the recorded compatibility rules. |
| Engineering tests | Test repository commands. Coverage also runs these tests. |
| Icon generation | Checks icon generation, which the complete test suites do not check. |
| Package creation and validation | Checks package compatibility before merge. Packages and Release create packages later for publication. |
| Transport tests | Test communication between client and server. The normal functional suite does not replace them. |
| Clean trimmed Blazor publish | Checks warnings from removing unused code during publishing. A normal build does not replace this check. |

Package creation took a median of only three seconds.
Removing it would save little and could hide compatibility failures before merge.

Keep the long test jobs independent of Fast gate.
They currently start without waiting for it.
Fast gate therefore saves no long-job starts or runner time through job dependencies.

For example, making functional tests wait for Fast gate would delay their start by roughly the Fast gate duration.
Every passing build would wait longer.
This sample contains no Fast gate failure that would show a benefit from that delay.

Also keep each runner's own build for now.
Copying whole `bin` and `obj` folders between runners would add downloads and job dependencies.
It would also make correctness depend on which files an earlier build had produced.
Measure the benefit before adding that work.

## 3. Test collecting coverage during the existing test runs

Coverage records which lines of product code the tests execute.
Today, GitHub runs the normal suites and then runs the same suites in a separate workflow with coverage recording.

For example, functional tests run in Build & Test.
Coverage builds the solution again and runs the complete functional suite again.
The Cosmos suite also runs in both workflows.

A possible change is to record coverage during the existing functional, Cosmos, and transport test runs.
A later job could then combine their coverage files and create the report.
Keep those test runs on separate computers.

This needs more investigation than cancelling old builds.
Coverage recording can change execution timing.
Combining the runs would also remove the separate run without coverage recording.

One actual failure shows why that matters.
[Coverage run 45031073560](https://github.com/azabluda/InfoCarrier.Core/actions/runs/45031073560/job/137234575615)
failed a cancellation test.
The test expected `OperationCanceledException`.
It received `IOException` containing `TaskCanceledException`.
The [normal build](https://github.com/azabluda/InfoCarrier.Core/actions/runs/45031073562) passed for the same source revision and event.
The [coverage audit](coverage-audit.md) records the later correction.

The failure shows that the two runs can take different execution paths.
It does not prove that a second complete run is always necessary.
It does mean that combining runs could move a timing-related failure into a required check.

Before deciding, compare both ways of running tests on one exact source revision.
Check test outcomes, total runner time, time until required checks finish, and the completeness of coverage files.
Historical median times cannot answer that comparison because the code and tests changed during the review period.

A combined design must preserve:

- Every existing test assertion and the required check names.
- The normal test-result files and files explaining test overrides.
- Failure reporting and failure propagation to required checks.
- The coverage report for the same three product assemblies.
- Existing branch names and report publication.

Keep engineering tests running too.
Their coverage file is empty because the coverage filter includes only product assemblies.
The coverage audit already established this result.

The 1,596.6 runner minutes spent on Coverage show the size of the repeated work.
They are an upper limit on possible savings.
Coverage recording, file uploads, and report creation would still take time.

Another option is to run coverage on main and on selected pull requests or manual requests.
Normal required tests would still run on every pull request.
However, unselected pull requests would lose automatic coverage feedback.
That option needs an explicit owner decision because it changes when feedback is available.

## 4. Measure package caching before sharing build outputs

A NuGet cache keeps downloaded dependency packages for later runs.
No .NET workflow in this snapshot enables that cache.

For example, a later runner could reuse downloaded packages.
It would still restore dependencies and compile the code.
It should not reuse an earlier runner's generated build files.

Test a package-only cache.
Its key should include the operating system, software development kit configuration, dependency declarations, and restore configuration.
Keep secrets and generated outputs out of the cache.

Fast gate spent 1,506 seconds restoring dependencies across 80 runs.
Even removing all that time would save only 25.1 minutes for that check.
Downloading and saving the cache would reduce the saving.
Most runner time comes from tests.

Measure a cache hit and a cache miss before deciding.
GitHub describes cache access rules and explains why existing cache entries cannot be changed.
See the [dependency caching documentation](https://docs.github.com/en/actions/reference/workflows-and-actions/dependency-caching).

Keep the smaller workflows separate for now.
Docs used only 3.5 runner minutes.
Packages used only 8.6 runner minutes across six runs.
Their costs are much smaller than repeated complete test runs.

Keep slow comparisons manual and let the selected stores run in parallel.
A nightly schedule would add repeated work without a defined investigation.
Keep documentation publication manual and limited to release branches.

If documentation builds start waiting too long, separate their waiting group from the Pages deployment group.
Only deployment needs the shared `pages` lock.
Any change must retain the current publication rules.

## Required checks and publication rules

The active [main ruleset](https://github.com/azabluda/InfoCarrier.Core/rules/20973016)
requires these GitHub Actions checks:

| Required check | What failure must prevent |
|---|---|
| `Docs gates` | Merging a change with broken repository documentation links or heading links. |
| `Fast gate` | Merging a change that fails its build, compatibility, package, transport, or other checks. |
| `Spec tests` | Merging a change when either test worker fails, is cancelled, or is skipped. |

Keep these names and outcomes when changing workflows.
The `Spec tests` job waits for the functional and Cosmos workers and checks both results.

For example, a passing functional worker must not make `Spec tests` pass when Cosmos fails.
The combined check must report the failure.

The main ruleset also prevents branch deletion and force pushes.
It requires a pull request but requires zero approving reviews.
Administrators can bypass it.
Main uses this ruleset rather than the older branch-protection configuration.
The ruleset covers only the default branch, so this review does not establish protection for every release branch.

Coverage, the strict documentation site build, and slow comparisons are not required by this ruleset.
The `Spec suite` report always reports success and must remain informational.

Do not skip a whole required workflow through path filters.
If a selective check has no work, it still needs to return an explicit successful result.
Build & Test runs for merge groups, which test changes waiting in GitHub's merge queue.
Coverage and Docs do not.
They would need matching triggers before becoming required checks there.

### Release omits checks that its comment promises

Release says it runs the same checks as Build & Test.
Its commands omit:

- Wire compatibility.
- Engineering tests.
- Icon validation.
- Documentation heading links.
- The Cosmos suite.

Its comment that the document-store tier still needs an Entity Framework Core 11 provider is also outdated.

For example, Release could finish successfully without running any Cosmos tests.
A successful release run therefore does not prove that all Build & Test checks passed.
Decide which checks Release must repeat before reducing its work.

The `nuget-org` environment requires approval from `azabluda`.
Administrators can bypass this approval.
Keep the approval and the package dependency order.
This review does not run a release rehearsal, create a tag, or publish packages.

Packages currently publishes internal candidates independently of test results.
Waiting for Build & Test would delay when those packages become available.
That change needs a separate decision.

Package versions also differ by branch.
MinVer derives versions from Git history and uses different prerelease identifiers for the branch types.
Release uses a tag version.
A package built for one branch therefore cannot automatically replace a package built for another branch or tag.
Prove that versions and source revisions match before reusing published build files.

The [test policy](../../test-policy.md) and [architecture decision ADR-014](../../decisions.md)
keep slow comparisons optional and forbid committed expected Structured Query Language (SQL) output files.
The [validation policy](../../../CLAUDE.md) prefers complete hosted suites and focused local checks.
The reasons for these rules still apply.
The proposals keep those rules.

## What each workflow does

The descriptions use the workflow files at commit
[`c408f720`](https://github.com/azabluda/InfoCarrier.Core/tree/c408f720da1f944834b90616879ee04a1b4f9de3/.github/workflows).
Older release branches use their own workflow files.
All named workflows use GitHub-hosted runners.
None has a scheduled trigger.

### Build & Test

[Workflow file](../../../.github/workflows/build.yml).

It starts on pushes to `main` and `release/**`.
It also starts on pull requests targeting those branches or `issue-50-wire-versioning`, and on merge groups.
A manual run tests only Cosmos.

Automatic runs start documentation, Fast gate, functional, and Cosmos jobs independently.
Fast gate restores dependencies and builds the complete solution.
It then checks compatibility, engineering commands, icons, packages, smoke tests, transport, and trimming.

The functional and Cosmos jobs each restore and build their own test project.
Each runs its complete normal suite.
They upload separate result files.

`Spec tests` waits for both workers.
It downloads their results, creates a summary, checks both job outcomes, and uploads the combined files.
It also creates the test report.
A report failure does not fail validation.
Only a push to main updates the test badge.

There is no dependency cache or cancellation group.
Jobs fetch full Git history because version calculation needs tags.

### Coverage

[Workflow file at the reviewed revision](https://github.com/azabluda/InfoCarrier.Core/blob/c408f720da1f944834b90616879ee04a1b4f9de3/.github/workflows/coverage.yml).

It starts on pushes and pull requests to main.
It cancels older coverage runs for the same pull request or Git ref, such as a branch.

Two independent workers each restore and build the complete solution.
One runs the complete functional suite with coverage recording.
The other runs Cosmos, transport, and engineering tests in that order, also with coverage recording.

For example, if Cosmos fails in that worker, the later transport and engineering commands can be skipped.
A complete report therefore needs all test commands to finish.

`Coverage report` waits for both workers.
It downloads their coverage files and requires both workers to succeed.
It combines the files, creates a web report, uploads it, and runs octocov to publish review information.
Pull requests receive an informational comment.
Main provides the saved report used for later comparisons.

There is no minimum coverage percentage that must pass.
Tests and report creation can still fail.
The workflow uploads raw coverage files and the rendered report.
It has no NuGet dependency cache.

### Slow comparison

[Workflow file](../../../.github/workflows/slow-comparison.yml).

It starts only when requested.
The request selects stores and can specify an exact source revision.

SQLite and Firebird use separate Windows runners.
A failure in one does not stop the other.
Selected Cosmos query comparisons use a separate Linux runner.
Each job builds its relevant project and compares direct execution with execution through InfoCarrier.

SQLite and Firebird record the source revision and runtime environment.
Cosmos records the revision and uploads test results and emulator logs.
The uploaded files remain available for 14 days.

This workflow supports investigations and is not required for merging.
Windows also runs spatial comparisons that Linux does not run.
It has no dependency cache or cancellation group.

### Docs

[Workflow file](../../../.github/workflows/docs.yml).

It starts on pushes and pull requests to `main` and `release/**`.
Automatic runs require changes under `website/**` or to this workflow file.
It also supports manual runs.

The build runs MkDocs in strict mode and uploads the generated Pages site.
`Deploy` waits for the build.
It publishes only after a manual request from a release branch.

The workflow caches Python packages using `website/requirements.txt`.
All runs share the `pages` waiting group.
They wait rather than cancel an active run.
This means site validation also waits for that shared group, even when it will publish nothing.

### Packages

[Workflow file](../../../.github/workflows/packages.yml).

It starts on pushes to `main` and `release/**`, or on manual request.
Automatic runs ignore changes limited to Markdown, `docs/**`, or `website/**`.

One job restores and builds the complete solution.
It creates packages with `ContinuousIntegrationBuild` and publishes them to GitHub Packages.
These internal candidates can be installed before a stable release.

The workflow fetches full Git history for MinVer version calculation.
Branch types have different prerelease identifiers.
Publishing a duplicate version deliberately fails.

It cancels older runs for the same ref.
It has no dependency cache.
It does not wait for Build & Test to pass.

### Release

[Workflow file](../../../.github/workflows/release.yml).

It starts when a `v*` tag is pushed, or when a rehearsal is requested manually.

`Pack and release` restores and builds the complete solution.
It runs round-trip and smoke tests, transport tests, the complete functional suite, and a clean trimmed publish.
It then creates and uploads packages.

For a tag, it checks exact package filenames and creates a GitHub Release.
`Publish to nuget.org` waits for this job and the environment approval.
It downloads those packages.
It exchanges an OpenID Connect identity token for a temporary publishing key.
It then pushes packages in dependency order.

A manual rehearsal creates neither a GitHub Release nor a nuget.org publication.
Tag versions must match the actual packages.
Ordinary branch packages are not automatically interchangeable with them.

There is no dependency cache or cancellation group.

### Test report

[Workflow file](../../../.github/workflows/test-report.yml).

Build & Test completion starts this workflow.
Its `Spec suite` job runs only for a pull request from a fork, which is a separate repository copy.

The job reads the combined results file and creates an informational report.
It has permission to write reports in this repository.
It never downloads and executes the fork's source code.

It does not build, test, restore dependencies, or use a cache.
All 83 observed invocations skipped the job.
This review therefore contains no measurement of an actual fork-report execution.

### Other entries listed by GitHub

GitHub lists Quality Monitor as active, but its workflow file is absent from this source revision.
Its [latest run](https://github.com/azabluda/InfoCarrier.Core/actions/runs/38695584975)
was on a feature branch on October 15.
It had no runs during this review period.
It contributes no measured current runner cost.
Check whether that branch still needs it before disabling it.
The active listing alone does not justify a new required check.

GitHub also lists Dependabot Updates and Dependency Graph.
Neither ran during the review period.
GitHub manages these workflows rather than a repository job definition.
There is no repository job graph to combine here.

The [Dependabot configuration](../../../.github/dependabot.yml) requests monthly NuGet and GitHub Actions updates.
It deliberately excludes the framework dependency families.

## Measured time and failures

A runner minute measures one computer working for one minute.
If two computers work at the same time, both contribute runner minutes.
Your waiting time can therefore be shorter than the total runner time.

The following totals include setup, cleanup, failed work, and cancelled work.
They exclude time waiting for a runner.
They do not represent a bill.
Windows and Linux time are counted equally.

### Total runner time

The run counts below use each run's final result.
An earlier failed attempt can therefore belong to a run listed as successful.

| Workflow | Successful runs | Failed runs | Cancelled runs | Skipped runs | Runner jobs | Runner minutes |
|---|---:|---:|---:|---:|---:|---:|
| Build & Test | 61 | 22 | 0 | 0 | 383 | 2,329.0 |
| Coverage | 33 | 8 | 36 | 0 | 211 | 1,596.6 |
| Slow comparison | 9 | 11 | 0 | 0 | 45 | 475.8 |
| Packages | 6 | 0 | 0 | 0 | 6 | 8.6 |
| Docs | 11 | 0 | 0 | 0 | 12 | 3.5 |
| Release | 1 | 0 | 0 | 0 | 2 | 13.8 |
| Test report | 0 | 0 | 0 | 83 | 0 | 0.0 |

Coverage's successful runs used 825.8 runner minutes.
Its failed runs used 241.6.
Its cancelled runs had already used 529.2 before they stopped.

The 529.2 minutes cannot all be recovered.
Cancellation stops future work.
It cannot remove time already spent.

### Typical successful job times

The median is the middle time after sorting successful jobs from shortest to longest.
Failed and cancelled jobs are excluded from this table.

| Job | Successful jobs measured | Median seconds |
|---|---:|---:|
| Docs gates | 79 | 24 |
| Fast gate | 80 | 219.5 |
| Functional tests, separate worker | 63 | 963 |
| Cosmos tests, separate worker | 55 | 580 |
| Spec tests, combined result job or earlier combined test job | 59 | 43 |
| Coverage functional | 31 | 982 |
| Coverage Cosmos/transport/engineering | 32 | 557.5 |
| Coverage report | 35 | 90 |
| Slow SQLite | 9 | 1,603 |
| Slow Firebird | 12 | 124 |
| Slow Cosmos | 10 | 716 |
| Packages | 6 | 87.5 |
| Docs build | 11 | 18 |
| Release build, tests, and package creation | 1 | 814 |

Jobs run in parallel, so adding these medians would not give a typical workflow waiting time.
Also, code and test counts changed during the review period.
The Cosmos and coverage medians cannot establish how much coverage recording adds.

The exact reviewed revision provides a concrete example.
[Build 45507190681](https://github.com/azabluda/InfoCarrier.Core/actions/runs/45507190681)
and [Coverage 45507190672](https://github.com/azabluda/InfoCarrier.Core/actions/runs/45507190672)
tested that revision.

| Work | Normal build, seconds | Coverage, seconds |
|---|---:|---:|
| Functional worker | 702 | 940 |
| Cosmos worker | 932 | 817 |

The coverage Cosmos worker also runs transport and engineering tests.
These results show repeated execution.
They do not form a controlled comparison of coverage overhead.

The build's final required result finished at 23:23:43 Coordinated Universal Time (UTC).
Coverage finished at 23:24:19 UTC.

### What Fast gate detected

The 80 automatic builds consisted of 68 pull-request runs and 12 pushes.
Fast gate passed in every one.
Three manual Cosmos runs skipped it.

Fast gate therefore detected zero failures earlier during this period.
Its separate checks can still be useful.
The sample contains no failing example that measures their early detection benefit.

The 22 failed builds consisted of one documentation-link failure and 21 runs with specification test failures.
Among the separate workers, seven functional jobs failed and 18 Cosmos jobs failed.
Some runs had both failures.
One earlier combined job also failed Cosmos testing.
The combined result job repeated the worker failures; it did not find additional defects.

| Fast gate step | Median seconds | Where work repeats |
|---|---:|---|
| Restore dependencies | 17.5 | Other runners restore dependencies too. |
| Build the complete solution | 54 | Other jobs rebuild product and test dependencies, but individual test-project builds omit some samples and tools. |
| Wire compatibility | 9 | No equivalent check in the normal complete suites. |
| Engineering tests | 4 | Coverage runs them too. |
| Icon generation | 6 | No equivalent check in the normal complete suites. |
| Package creation | 3 | Packages and Release repeat creation later for publication. |
| Round-trip and smoke tests | 20.5 | Included in the complete functional suite. |
| Relational smoke tests | 30 | Included in the complete functional suite. |
| Transport tests | 17 | Coverage and Release repeat them. The normal functional suite does not replace them. |
| Clean trimmed Blazor publish | 42 | Checks a separate trimming requirement. Normal builds and coverage cannot replace it. |

### The documentation check caught a different problem

[Run 45074681272](https://github.com/azabluda/InfoCarrier.Core/actions/runs/45074681272/job/137369166835)
reported a broken heading link at 21:54:48 UTC.
The final combined test result finished at 22:12:16 UTC.
The link check gave useful failure feedback 17 minutes 28 seconds earlier.

MkDocs passed on that same push.
For example, a link can name an existing page but a heading that no longer exists.
The site build can pass while the heading-link check fails.
Keep both checks.

### Other failures and successful retries

[Coverage 44804929061](https://github.com/azabluda/InfoCarrier.Core/actions/runs/44804929061/job/136526802757)
failed while its [normal build](https://github.com/azabluda/InfoCarrier.Core/actions/runs/44804928970) passed.
Its log contains Cosmos emulator errors with `PostgresError(SqlState(E58P01), None)`.
That is different evidence from the cancellation assertion described earlier.
Do not count every coverage-only failure as a product defect or assume they share one cause.

[Slow comparison 44944716038](https://github.com/azabluda/InfoCarrier.Core/actions/runs/44944716038/job/136969386488)
failed SQLite tests using table-per-concrete-type inheritance.
Its [normal build](https://github.com/azabluda/InfoCarrier.Core/actions/runs/44944699124) also failed functional testing.
Those failures alone do not show that the comparison found a separate defect.

Across all slow runs, seven failed jobs stopped while checking out source code.
Another seven reached the comparison step.
A failure to obtain source code does not establish a difference between direct execution and InfoCarrier execution.

[Packages 45259860000, attempt one](https://github.com/azabluda/InfoCarrier.Core/actions/runs/45259860000/attempts/1)
failed restore with `NU1102`.
Validation needed the `InfoCarrier.Core` 11.0.0 baseline package, which nuget.org did not yet provide.
The retry passed.

[Coverage 45259860105, attempt one](https://github.com/azabluda/InfoCarrier.Core/actions/runs/45259860105/attempts/1)
failed the cancellation assertion before its retry passed.
The current source accepts the documented cancellation wrapper.
This historical failure does not require another assertion change.

Packages, Docs, and Release have no failed final run results in this period.
Earlier failures still matter, as the Packages retry shows.
Passing final results do not justify removing their checks.

All fork-report runs skipped.
Their execution time and actual behavior remain untested by this sample.

## How the evidence was collected

The review covers runs created from November 14, 2026, at 00:00 UTC through collection on November 28.
The last observed run was created on November 24.
Older records were used only to identify historical workflow entries.

The workflow files changed during this period.
Early Build & Test runs had one combined specification-test job.
Later runs split functional and Cosmos tests onto separate workers.
Times from the entire period therefore describe several workflow versions.

GitHub's application programming interface supplied all 281 runs, using all result pages.
The 198 runs outside Test report have complete job records with step times and results.
Each run's jobs fit one page of 100 entries.
The remaining 83 runs have a skipped workflow result.

The time tables use the latest visible set of jobs for each run.
That set can include successful jobs kept when only failed jobs were retried.
Coverage `45259860105` and Packages `45259860000` reached attempt two.
Their earlier failed attempts were examined separately, but their earlier failed-attempt time is excluded from the tables.
The other 279 records have attempt number one.

Runner duration is `completed_at - started_at` for each non-skipped job with runner labels.
Some `Spec suite` report checks appear in the jobs response without runner labels.
They do not represent runner work and are excluded.

The review read representative failure logs.
It does not treat every failed job as a separate product regression.
For example, a worker failure and the later combined-result failure can describe the same failed tests.

The old-build cancellation estimate groups pull-request builds by source branch.
For each run, it finds when the next run was created.
It counts only job execution after that time.
It includes later jobs that had not started yet.
This assumes cancellation is immediate and all later work on the old version is unnecessary.
That is why 352.1 runner minutes is an upper estimate.

Temporary evidence is under `artifacts/ci-review-290/` and is not in version control:

| File | Contents |
|---|---|
| `recent-pages.json` | Run records from all result pages. |
| `jobs-<run>.json` | Jobs and step times for a run. |
| `metrics.json` | Runner durations grouped for analysis. |
| `log-<job>.txt` | Representative failure logs. |
| `ruleset-main.json` | Main's required checks and branch rules. |
| `environment-nuget.json` | nuget.org approval settings. |
| `cancellation-model.json` | Estimated work after newer pull-request runs started. |

This document records dated results and links.
It does not add expected test-output files to the repository.

To repeat collection, use authenticated `gh api`, the GitHub command-line tool's interface request command:

```text
repos/azabluda/InfoCarrier.Core/actions/workflows
repos/azabluda/InfoCarrier.Core/actions/runs?per_page=100&created=%3E%3D2026-11-14
repos/azabluda/InfoCarrier.Core/actions/runs/<run>/jobs?per_page=100
repos/azabluda/InfoCarrier.Core/actions/jobs/<job>/logs
repos/azabluda/InfoCarrier.Core/rulesets/20973016
repos/azabluda/InfoCarrier.Core/environments/nuget-org
```

Use `--paginate --slurp` to collect every page of run records into one result.
Match jobs to their requested run and exclude records without runner labels.
Group durations by workflow and job name.
Count whole-run results separately from failed jobs.

## Implementation update, November 28, 2026

The owner approved cancelling old pull-request builds and combining normal tests with coverage.
The branch now removes the two repeated smoke steps from Fast gate.
Functional, Cosmos, and transport tests each record coverage during their existing test run.
Engineering tests still run once in Fast gate, without an empty product-coverage recording.

The coverage report now runs within Build & Test after its three input jobs finish.
The separate Coverage workflow is removed.
The required check names and existing report publication scope remain the same.
Pushes, manual runs, and merge groups have independent cancellation groups.
Only a newer update to the same pull request cancels an older build.

Hosted acceptance passed on merge revision `61ba63838eefc64113dbeb9a0fbbdf96a98032e2`.
The [combined run](https://github.com/azabluda/InfoCarrier.Core/actions/runs/46186564727)
and [temporary control run](https://github.com/azabluda/InfoCarrier.Core/actions/runs/46186564841)
used that same revision.
Every test name and outcome matched between executions with and without coverage recording.

| Suite | Passed | Failed | Total | Outcome differences |
|---|---:|---:|---:|---:|
| Functional, each mode | 30,377 | 0 | 30,614 | 0 |
| Cosmos, each mode | 5,400 | 0 | 6,040 | 0 |
| Transport, each mode | 428 | 0 | 428 | 0 |

The test counters come directly from each result file.
The combined report contains the same three product assemblies and 165 source files as the main baseline.
It reports 10,426 coverable lines and 9,974 covered lines.
Every line's covered or uncovered state matches both the raw-input union and the main baseline.
The [coverage comment](https://github.com/azabluda/InfoCarrier.Core/pull/294#issuecomment-7245562149)
found the existing main baseline and published the comparison successfully.

The functional test step took 1,090 seconds with coverage and 962 seconds without it.
Cosmos took 711 seconds with coverage and 805 seconds without it.
Transport took 19 seconds with coverage and 21 seconds without it.
These are single-run observations on separate hosted computers, not a general performance guarantee.
Combining runs removes repeated execution, but coverage recording can delay a required test result.

The cancellation trial also passed.
[Build 46186471331](https://github.com/azabluda/InfoCarrier.Core/actions/runs/46186471331)
stopped its long-running jobs after the newer pull-request update started.
Its combined result correctly rejected cancelled workers, and the replacement run passed.

The temporary control workflow is removed from the final configuration.
Raw uploads select the original coverage file from each execution.
This avoids merging the identical copies that test-result logging adds under its attachment directories.
Specification artifacts keep their existing attachments.
The final cleanup revision must also pass its normal workflow checks before owner review.
The pull request records that final result.

Slow-comparison automation remains a separate proposal.
For example, an automatic comparison could report an extra database command while the normal result tests pass.
That difference would remain visible for review, without adding the comparison to the required merge checks.
A confirmed product defect still needs a fix and a normal regression test.
An accepted difference needs an explained test reason.
Do not automatically accept differences or change expected output to make the report pass.
The existing manual triggers and required merge checks are unchanged.

The proposed automatic comparison would still report failure when it finds an unexplained difference.
Optional means that GitHub does not require this check for merging.
It does not mean that the workflow hides failures with an unconditional success result.
An optional failed comparison can still give the pull request a red status icon.
GitHub can allow merging because the required checks passed, while the comparison remains visibly failed.
Do not use an unconditional success result to hide an unexplained difference.

| Example finding | What to do | What blocks merging automatically |
|---|---|---|
| Normal tests return the wrong customer. | Fix the result regression. | The existing required test check. |
| Both paths return the correct customer, but InfoCarrier issues an extra database command. | Read the comparison, determine whether the command is necessary, and fix a confirmed defect. | The comparison remains optional; the finding still needs review before owner merge approval. |
| A documented intentional difference appears. | Check that its typed test reason explains the actual difference. | An already explained difference can pass comparison. No new required check is introduced. |
| Source checkout fails before testing starts. | Correct or retry the setup failure. | This does not establish a product regression. The ordinary required checks still apply. |

For automatic scheduling, select relevant stores after query-related changes.
Shared query, serialization, model, or provider-dependency changes should select all applicable stores.
Keep exact-revision manual runs for investigation.
Review the comparisons for the final source revision before completing a pull request.
Changing these triggers remains a proposal, outside the approved cancellation and coverage consolidation.

The release-check discrepancy also remains a separate decision.

## Slow-comparison scheduling update, November 29, 2026

The owner approved automatic comparisons after relevant pull requests become ready for review.
SQLite, Firebird, and Cosmos run on separate computers, alongside normal validation.
Relevant changes include product code, specification tests, shared test infrastructure, dependencies,
and the comparison workflow itself. Documentation and artwork alone do not select a pull request.

Draft pull requests use manual comparisons only.
Opening or reopening a ready request, marking a draft ready, or updating a ready request selects all three stores.
New updates cancel older automatic comparisons for that request.
Returning to draft cancels an active automatic run and starts no comparison jobs.
Manual requests keep their existing store and exact-revision choices and do not cancel each other.
Main pushes and nightly schedules do not start comparisons.

For example, marking a serializer-change request ready starts all three stores.
Opening a documentation-only request starts none.
The file filter examines the whole pull-request diff.
A later documentation-only commit on the serializer request can therefore start another comparison.
This uses GitHub's existing filtering rather than adding a separate change-classification program.

Unexpected differences remain visibly failed.
The comparison jobs are still absent from the required merge checks.
A confirmed defect needs a fix and a normal regression test.
Intentional differences need explained test reasons; there is no automatic acceptance of changed results.
The [architecture decision amendment](../../decisions.md#amendment-2026-11-29-automatic-comparisons-for-ready-pull-requests)
records why the existing live-comparison and temporary-output rules still apply.

Hosted trigger acceptance is in progress in
[pull request #295](https://github.com/azabluda/InfoCarrier.Core/pull/295).
The [initial draft run](https://github.com/azabluda/InfoCarrier.Core/actions/runs/46207213810)
started no comparison runners.
The [ready-for-review run](https://github.com/azabluda/InfoCarrier.Core/actions/runs/46207265912)
started SQLite, Firebird, and Cosmos independently.
Returning to draft cancelled all three jobs.
The [replacement draft run](https://github.com/azabluda/InfoCarrier.Core/actions/runs/46207307417)
started no comparison runners.

A [manual Firebird control](https://github.com/azabluda/InfoCarrier.Core/actions/runs/46207241520)
selected only Firebird and remained independent of those cancellations.
It tests the explicitly selected source revision `473ea1840a02dcd539a36b0fe4c3433dc0ca0593`.
Marking the request ready again started another three-store run.
The next update tests replacement of that run. Final comparison and normal results remain pending.
