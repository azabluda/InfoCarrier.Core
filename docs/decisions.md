# Design Decisions (ADR log)

Record of design decisions for InfoCarrier.Core v2. Each entry states context, decision,
and rationale.

### Configuration supersession, 2026-10-24

Version 11 replaces the configuration-only marker interfaces and legacy registration helpers named
in historical entries below. Applications use client/server options and ordinary shared methods
through `ConfigureShared`. Each server reads an immutable configuration snapshot; direct construction
accepts the same `InfoCarrierServerOptions`. Standard mappers are automatic. The caller-identity
interface remains a transport behavior seam. See the [current design](plans/v11/configuration-api-design.md).

> **Status note.** The pre-implementation research phase closed 2026-07-22
> ([`research-findings.md`](research-findings.md)); the project is now in **implementation**
> (see [`roadmap.md`](plans/v10/roadmap.md)). Each entry is marked:
> - **LOCKED** — decided and binding; reversing requires a dated supersession edit here.
> - **PROVISIONAL** — current best understanding, **subject to change** as research
>   continues. Provisional entries shape the specs but are not yet commitments; each links
>   to the open research questions that must be resolved to lock it.

Related: [`architecture.md`](architecture.md) · [`expression-serialization.md`](expression-serialization.md)
· [`wire-protocol.md`](wire-protocol.md) · [`research-infrastructure.md`](research-infrastructure.md)

---

## ADR-001 — Serialization engine: greenfield, spec-only — LOCKED (2026-07-19)

**Context.** The expression serializer is the heart of InfoCarrier. Remote.Linq + Aqua
are the canonical prior art and v1's engine. Research (see
[`expression-serialization.md`](expression-serialization.md)) shows they provide a proven
~80% (node DTOs, shape-based `TypeInfo`, `DynamicObject`, translators, partial-eval) but
with gaps that conflict directly with v2's stated goals.

**Decision.** Build the serialization engine **from scratch**, using Remote.Linq's and
Aqua's designs **as a written specification only**. No NuGet dependency on Remote.Linq or
Aqua; no source fork.

**Rationale.**
- v2 requires **AOT/trimming compatibility** — Aqua's unknown-type fallback is RuntimeIL
  emission (`TypeEmitter`), which is not AOT-safe, and its legacy path uses
  `FormatterServices` (obsolete SYSLIB0050 on .NET 8+).
- v2 is **DI-first** — Remote.Linq relies on a mutable static `TypeResolver.Instance`.
- v2 requires a **versioned wire envelope** and **strict server-side allowlists** — neither
  package has wire versioning or execution allowlists.
- Adopting the packages as-is would import all four conflicts; wrapping them leaves the AOT
  and DI goals unmet.

**Consequences.** We re-implement: serializable expression node DTOs, shape-based type
identity, dynamic value objects, bidirectional translators, partial evaluation. In return we
get: canonical deterministic serialization (enables a compiled-query cache), a versioned
envelope, allowlists on by default, DI-resolved components, and a clean AOT path.

## ADR-002 — No SpecKit / no constitution file — LOCKED (2026-07-19)

**Context.** The project's original implementation prompt (superseded by the specs in
`docs/`) mandated a SpecKit "constitution" rulebook (`docs/constitution.md`) before any
code.

**Decision.** Do **not** adopt SpecKit. Never create `docs/constitution.md` or any
constitution/rulebook file; drop all "SpecKit Planning Phase" framing. The constitution's
*content* (test-skip policy, build discipline, architecture guardrails) is preserved as
ordinary working agreements inside the relevant specs and `README.md` — not as a separate
governing artifact.

**Rationale.** User direction. Process overhead is kept proportional to a single-maintainer
greenfield project; rules live next to the work they govern.

## ADR-003 — Pre-implementation first, then fixed build order — LOCKED (2026-07-19)

**Context.** "Start implementation" was given, but extensive third-party code study must
precede writing our own code.

**Decision.** Two-stage execution:
1. **Pre-implementation (current phase)** — study `subrepos/*` (efcore authoritative;
   rlinq / aqua / infocarrier-v1 inspiration-only), author the spec docs, and resolve the
   open research questions tracked in each spec. **No product code is written in this
   phase.**
2. **Implementation** — begins only after the specs' open questions are resolved, then
   follows the fixed build order below (constitution step voided by ADR-002).

**Build order (implementation sequence):**

| Step | Deliverable |
|---|---|
| 1 | Solution + projects (`InfoCarrier.Core`, `InfoCarrier.Core.Abstractions`, functional tests) |
| 2 | Common DTOs (wire envelope, Query/SaveChanges request/result) |
| 3 | `IInfoCarrierClient` / `IInfoCarrierServer` contracts |
| 4 | Test infrastructure (`InfoCarrierBackendTestStore`, in-process JSON round-trip transport) |
| 5 | Server-side query execution |
| 6 | Client-side `IDatabase.CompileQuery` capture |
| 7 | Expression serialization (client → wire) |
| 8 | Result materialization (wire → client) |
| 9 | Server expression rewriting (stubs → `DbSet<T>` → `QueryRootExpression`) |
| 10 | SaveChanges pipeline (incl. M2M from day 1) |
| 11 | First green InMemory Northwind functional test |
| 12 | Expand coverage incrementally; add SqlServer (Docker) tests |
| 13 | Sample apps; CI/CD workflows; performance profiling |

**Rationale.** Locks the build order while acknowledging the specs are not yet final; the
sequence builds a vertical slice so harness and wire are validated before the hardest part
(expression-serialization fidelity) is hardened.

## ADR-004 — Test strategy: inherit `EFCore.Specification.Tests` — LOCKED (2026-07-19)

**Context.** v1's pain point was test-suite ambition: ~12,890 tests retrofitted late.

**Decision.** Consume the **`Microsoft.EntityFrameworkCore.Specification.Tests` NuGet
package** (not source), and inherit Microsoft's test base classes via an InfoCarrier
fixture — the v1 pattern, rebuilt against EF Core 10. Build coverage **incrementally**,
starting with the **InMemory** backend, then SQL Server (Docker, not LocalDB). Many-to-many
`SaveChanges` is tested from day one.

**Rationale.** Maximum, authoritative coverage with minimal hand-written tests; the v1
fixture architecture (client `TestStore` wrapper + backend store doubling as
`IInfoCarrierClient` + JSON round-trip simulation) ports cleanly (see
[`architecture.md`](architecture.md) §Test Strategy).

**Amended 2026-09-15 — the inherited suite is green, and every override says why.** The decision
above stands: the specification bases are inherited and are the coverage goal. What changes is how
a test that cannot pass as EF wrote it is treated. **Until this date the rule was "a red test is
information"**: such a test was left failing, never skipped or overridden to make the suite green,
and CI gated the direction of the failure count against `test/known-failures.txt` (the "spec
ratchet", roadmap §CI strategy). That rule is replaced, and the ratchet and its baseline are deleted.

**The new rule is Microsoft's own, made stricter in traceability.** EF Core's providers keep their
suites green by overriding what their store cannot do. This repository does the same, and every
override of a specification test carries a typed attribute that says **what** the store or this
provider does and **where** that is shown: `StoreLimit`, `StoreDefect` (with its section in
`upstream-defects.md`) or `StoreIssue` for the store, `InfoCarrierDesign` for a recorded decision of
this provider, and `InfoCarrierDefect` with an issue of this repository for a defect that is not fixed
yet. The reference is EF's own override at the pinned release commit, a wire-free control test, an
ADR or document heading, or an issue number. **A skip is allowed only where upstream skips the same
test**, with upstream's words. `OverrideAudit`, a test in each spec project, fails the run on any
override that breaks these rules, and writes the audit of what the suite does not check and why.

**Why the old rule went.** A red test is information about this provider only when this provider
could make it pass. Most of the last nineteen could not, by design or because of someone else's
defect, so each red restated a known fact on every run, and the count hid which reds were new. A
green suite with unreferenced overrides would be worse, which is the failure the stricter rule
exists to prevent: an override of 2026-09-14 in Tier D asserted three rows where five are correct.
Converting the last nineteen found two real InfoCarrier defects that the red count had hidden
(#52, #113), and three standing classifications that measurement disproved.

**What it does not change.** Silently suppressing tests stays v1's failure mode and stays forbidden:
an override without a checked reason fails the build. [`test-policy.md`](test-policy.md)
is the reading; CLAUDE.md's guardrail says the same since the same commit.

## ADR-005 — Research subrepos: ignored, no un-ignore exceptions — LOCKED (2026-07-19)

**Context.** `subrepos/` holds four cloned repositories for source-level reference.

**Decision.** The whole `subrepos/` tree is git-ignored with **no** un-ignore exceptions for
nested folders. Contents are external code plus machine-generated CodeGraph indexes
(`.codegraph/codegraph.db`), both non-portable and regenerable. Pinned revisions are recorded
outside the ignored tree in [`research-infrastructure.md`](research-infrastructure.md).

**Rationale.** Nothing inside `subrepos/` is ours to commit; notes about them belong in
`docs/`, not inside a clone.

## ADR-006 — Pipeline approach: raw capture at `IDatabase.CompileQuery` — LOCKED (2026-07-22)

**Context.** Two candidate capture points for the client query: **(A)** post-translation
(capture EF Core's already-processed query) vs **(B)** raw capture (intercept the LINQ
expression before EF's query pipeline).

**Decision.** **(B) raw capture.** The client intercepts the LINQ expression at
`IDatabase.CompileQuery` before EF's translation pipeline, replaces queryable roots with
stubs, substitutes compiled-query parameters as plain constants, and ships the tree. The
server owns translation against the real provider.

**Rationale.** Post-translation trees contain shaper delegates and provider-specific nodes
that are not portable across the wire and not re-executable on a different provider. Raw
capture keeps the tree re-translatable server-side — the same reason rlinq serializes the
pre-translation tree, and the pattern v1 proved. See
[`research-findings.md`](research-findings.md) §1.

**Supersedes.** PROVISIONAL entry of 2026-07-19 (evaluate both). Locked after EF Core 10
query-pipeline study.

## ADR-007 — CodeGraph research tooling: `@colbymchenry/codegraph` via npx only — LOCKED (2026-07-19)

**Context.** Large reference codebases (especially `subrepos/efcore`) need fast structural
queries.

**Decision.** Use **`@colbymchenry/codegraph`** as the only code-graph tool, invoked
**exclusively via `npx`** — never `npm install -g`, never the interactive installer, never
assuming it is on `PATH`. One MCP server entry in `.vscode/mcp.json`; subrepos are indexed
one-shot (no file watcher, `CODEGRAPH_NO_DAEMON=1`). Do not use the `codebase-memory` skill.

**Rationale.** Reproducible, install-free tooling that any contributor (or agent) can run
identically. See [`research-infrastructure.md`](research-infrastructure.md).

## ADR-008 — Serializer design: rlinq/aqua patterns, EF-metadata-driven — LOCKED (2026-07-22, recorded 2026-08-01)

> **Record note.** [`research-findings.md`](research-findings.md) §"Locked consequences"
> declared this ADR locked on 2026-07-22, and
> [`expression-serialization.md`](expression-serialization.md) §3 +
> [`implementation-plan.md`](plans/v10/implementation-plan.md) both cite it — but the entry was never
> written into this log. Recorded here retroactively from those sources. No decision changed;
> this closes a dangling reference.

**Context.** ADR-001 commits to a greenfield serializer using Remote.Linq and Aqua as written
specification. That leaves the actual design open: which patterns to adopt, and which of their
properties to deliberately reject.

**Decision.** rlinq-style node DTOs + aqua-style shape-based type identity, with eight binding
constraints (expression-serialization §3):

1. **EF-metadata-driven mapper** — entities map via `IModel` metadata (entity types, shadow
   properties, keys, value converters), never blind public-reflection walks.
2. **Strict allowlists ON by default** — allowed node kinds, allowed `MethodInfo`s (Queryable /
   Enumerable / `EF.Functions` / model-bound members), and allowed deserializable types (model
   entities + registered projection types).
3. **DI everywhere** — no statics (rlinq's `TypeResolver.Instance` is the anti-pattern).
4. **Versioned envelope** — protocol version in every message from day 1.
5. **Reference-preserving serializer** — circular navigation references must survive.
6. **Canonical, deterministic serialization** — enables a compiled-query cache keyed by
   structural hash.
7. **Explicit enum maps** — no int-casting across the System↔remote boundary.
8. **No `FormatterServices`, no IL-emit** — instances via EF materializer paths or matched
   constructors; values read through properties / EF `IProperty` accessors so lazy-loading
   proxies forward correctly.

Node set is the minimal one of research-findings §5 (no Block/Loop/Try/Goto/Switch/Label);
entity identity on the wire is EF entity-type name + key values per §7 — entities must never
merge by shape, projections may.

**Implementation status (2026-08-01, revised).** Constraints 1, 3, 4, 5, 7, 8 are implemented.

**Constraint 2 — type allowlist: implemented.** `TypeAllowlist` is on by default and derived
from the model (entity CLR types + mapped property types) plus a fixed set of framework types
and explicitly registered projection types. `TypeNodeResolver` still resolves a name before
checking it — the name has to be resolved to know what it denotes — but nothing is constructed
until it clears the list. This closes the remote-code-execution vector: the deserializer can no
longer be told to instantiate an arbitrary type by name.

**The *method* allowlist half of constraint 2 closed in C30 (2026-08-10), and this paragraph said
otherwise until 2026-08-24.** `NodeToExpressionTranslator.Admit` now requires two things at once:
the declaring type must clear `TypeAllowlist`, and the method must be **public**, or one of the two
non-public methods named in `AllowedNonPublicMethods` (`NotQuiteInclude`, `ExecuteUpdate`).

**That is not literally the list this ADR asked for**, and saying so is the point of recording it
here. The ADR wrote "Queryable / Enumerable / `EF.Functions` / model-bound members"; what shipped is
public-by-default on an allowed declaring type. The decision is unchanged and this is not a
supersession: constraint 2 asked for a default-deny method gate and there is one. What a future
reader needs to know is its exact shape, because it decides what is reachable. `IgnoreQueryFilters`
is public on an allowed type, so nothing today can refuse it by name, which is the mechanism behind
the open design question in
[`plans/v10/cold-read-findings.md`](plans/v10/cold-read-findings.md) §1.

The network transport shipped in M8 with this gate in place, which is what the old wording,
"still required before a network transport ships", was asking for.

> **What enabling it revealed.** Failures went 32 → 1,421 of 4,247. **1,197 are anonymous or
> other compiler-generated projection types, and ~108 more are client-only DTOs** — together
> ~31% of the suite, all of it the projection split (requirements §3, milestone M2). Those tests
> were passing only because the in-process transport shares an `AppDomain`, so an assembly scan
> found types no network server could ever have. The estimate before this landed was ~16 tests.
> This is the same class of self-deception recorded against G4e, at roughly eighty times the
> scale.

Constraint 6 (canonical form) is not exercised: no compiled-query cache exists, and
**building one is out of scope for v10** (2026-08-24, owner's decision; `plans/v10/roadmap.md`, M8
exit criteria). The constraint itself stands unchanged and nothing in the code contradicts it. It
was never a correctness item, which is why it could be deferred without touching this ADR's
substance: EF's own `ICompiledQueryCache` already caches what the client's `CompileQuery` returns,
so what repeats per request is serialization and translation, and that returns the same answer every
time.

### Amendment 2026-10-06 — helper parity requires shared public members and explicit registration

The owner requires backend behavior parity for public helpers present and explicitly admitted on
both ends. The existing expression transport sends these helpers to the actual provider, which
decides translation or refusal. A missing registration, or a genuinely client-only helper such as
a private method, is outside that parity goal. Own tests pin the observed local behavior instead
of imposing the inherited EF store's refusal. This replaces H40/H42/H43's parity-only client
refusal rules, not the general client-filtering guard. All eight constraints above remain binding;
in particular, registration never grants access to private methods.

### Amendment 2026-10-26 — explicit wire identification and deferred migration

[Issue #50](https://github.com/azabluda/InfoCarrier.Core/issues/50) establishes the version 11
compatibility boundary with independent integer wire contract 3. Buffered envelopes and streamed
query bodies identify requests; envelopes and query start frames identify responses. Unsupported
requests are refused before operation execution, and clients check responses before interpreting
results or faults. Missing request identification is zero and is refused. HTTP refusals identify
both versions in response headers and are raised as `InfoCarrierProtocolException` by updated
clients. Legacy peers retain their existing diagnostic behavior.

Streamed HTTP queries use the new `InfoCarrier-Stream-Operation` selector. The legacy
`InfoCarrier-Operation` selector is refused. An older server cannot ignore the body version and
execute the new request through its unversioned stream path; without the old selector it attempts
an envelope and refuses the missing required operation and payload.
The new selector requires an `InfoCarrier-Protocol-Version` request header, checked before body
deserialization; the body identification is checked too. Unsupported future formats are refused
without requiring their query bodies to match the current serializer's shape.

The reason for constraint 4 still holds: an unidentified contract cannot support independent
deployments safely. Explicit identification on both paths applies that reason to streaming without
adding an envelope around the query stream. The support promise is current and previous minor
within version 11, with 11.0 supporting only 11.0. Version 10 compatibility is excluded. Package
release support is separate from wire admission; sharing a wire version does not extend the
support promise or prove matching semantics.

The owner explicitly excluded a migration mechanism. No converters, speculative adapter interfaces,
or artificial breaking change are introduced. Actual contract changes are needed to assess
correctness, design quality, and flexibility. The [follow-up story](plans/v11/wire-versioning.md#follow-up-story-design-and-validate-migration-against-real-contract-changes)
defines that work, with issues [#99](https://github.com/azabluda/InfoCarrier.Core/issues/99) and
[#220](https://github.com/azabluda/InfoCarrier.Core/issues/220) as potential sources of real examples.
Neither is assumed to change the wire or to be migratable.

Small fixed old request examples are allowed for refusal tests, per the owner's explicit decision
on 2026-10-26. A red means fix admission or diagnostics, not regenerate a captured baseline. They
do not replace published-client compatibility acceptance tests and do not change ADR-014's ban on
committed slow-run output. Published previous-minor acceptance starts with 11.1 against published
11.0, in separate client and sample-server processes.

### Amendment 2026-10-29: structural change detection

The owner requires a deterministic structural check before issue 50 completes. The implementation
uses effective System.Text.Json metadata and authored probes of the handwritten frame codec.
Known compatible additions can retain their wire integer. Incompatible changes require an explicit
fresh allocation; unclassified changes stop for coverage or classification work. Meaning changes
remain the developer's responsibility, and a manual increase needs no structural difference.

The owner superseded the exclusion of committed generated contract descriptions on 2026-10-29.
Rebuilding old source depends on old toolchains, package feeds, and build configuration remaining
usable. Instead, preserve the effective contract while that revision builds. The initial description
in `docs/wire-contracts/current.json` matches development revision `1d8eb806291d15b1233fcdabb855b30843d31f63`.
Later target branches and release revisions retain their own descriptions in Git.

ADR-014's concern about regeneration hiding a regression still holds. Updating a candidate
description cannot replace the target branch's protected description. The check must compare the
actual candidate against that protected reference before recording an update, and must verify that
the committed candidate description matches its implementation. The owner explicitly authorized
this restricted snapshot workflow. Captured traffic and generated SQL acceptance baselines remain
excluded. Frame probes and classifier tests remain authored promises exercised with mutations.
Allocation history is authored source: a failure means restore history or allocate a fresh number.

The strongest cost is maintaining explicit coverage for bytes containing other contracts and for
handwritten encoding. The bounded experiment demonstrated ordinary property changes and positional
swaps without a general schema solver or a second language runtime. This remains a structural check;
application-specific JSON, arbitrary converter behavior, and undiscovered handwritten routes are
excluded as documented in the [wire contract](wire-protocol.md#structural-compatibility-check).
No migration or published-client framework is introduced.

### Amendment 2026-11-01: standard schema descriptions

The committed description now uses JSON Schema Draft 2020-12. Standard keywords describe the
covered object, scalar, variant, and frame shapes. `x-infocarrier` annotations retain directions,
effective serializer settings, numeric assignments, named frame positions, inventory, and allocation
information that ordinary validation does not express. Description format 2 remains independent
of wire version 3. Historical format-1 descriptions remain readable from their protected revisions.

This changes storage, not the wire representation or compatibility policy. The existing bounded
comparer still decides compatibility; no general schema solver, runtime schema endpoint, or code
generation requirement is added. Standard validators provide independent format and message-shape
checks. Unknown constraints or inconsistent annotations stop as incomplete analysis, even after
a version increase. Recording still requires comparison with the protected target description.

### Amendment 2026-11-02: migration experiment ownership and contract copies

For the migration follow-up in [issue #262](https://github.com/azabluda/InfoCarrier.Core/issues/262),
the owner selected explicit AI-written C# mappings and complete physical copies of the entire
contract type set for each supported protocol version. Unchanged contract declarations are copied
too. No mapping library or contract generator is selected for the initial experiment.

The owner now permits an artificial breaking change for exploratory validation, while preferring
a useful change that can remain as legitimate protocol version 4. This supersedes the earlier
real-change-only restriction for the follow-up experiment, not issue 50's completed scope.
Artificial evidence must remain labelled and cannot establish compatibility with unrelated real
changes. The reason for requiring representative changes still holds for production claims:
structural conversion does not prove preservation of meaning, client behavior, or database effects.

Version 10 exclusion, the published previous-minor acceptance obligation from 11.1, protected
structural descriptions, and independent semantic validation remain unchanged. The selected
physical copies increase maintenance and code size; their benefit is isolation of historical
definitions from current edits. The [research note](plans/v11/wire-migration-research.md) records
the alternatives and the candidate change assessment. No protocol integer is allocated by this
decision, and no production migration mechanism is approved merely by documenting the experiment.

### Amendment 2026-11-03: live protocol 4 contracts and implementation approval

The owner approved implementing the typed-query candidate: replace the inner encoded query and
buffered row payloads with typed objects while retaining the serializer-independent outer bytes.

There are two complete contract sets in total. The existing data classes become the live protocol 4
contracts and the initial canonical representation. Only protocol 3 gets an additional frozen
physical copy. Do not create a redundant protocol 4 copy or a third complete canonical model.
Explicit handwritten mappings connect frozen protocol 3 definitions to the live data classes in
both directions. The frozen set includes nested definitions, enums, serializer contexts, and its
frame codec. When a later protocol is introduced, the outgoing live set can be frozen in turn.

The earlier folder suggestion containing both `Wire/V3` and `Wire/V4` is superseded. Implementation
uses `Wire/V3` for historical definitions and the existing locations for the live classes.

### Amendment 2026-11-03: dependency-injected protocol codecs

The owner rejected version-specific branches accumulating in `InfoCarrierWireProtocol` and selected
ordinary dependency injection for protocol implementations. Each `IWireProtocolCodec` owns its
version's message encoding, operation vocabulary, and stream framing. Historical codecs call
handwritten mapping helpers to convert historical data to the live representation and back.
The current codec uses the live classes directly and needs no separate mapper.

Client and server role registration adds the built-in singleton codec services and an injectable
`InfoCarrierWireProtocol`. The selector receives the host's codec collection through its constructor.
Hosts can replace that collection using ordinary service registrations. Duplicate versions and a
missing current codec fail as configuration errors. There is no static codec registry, assembly
scan, or runtime mapper discovery. A lookup inside the selector indexes its injected services;
it does not construct another dependency injection container.

Default serializers use the same host selector, with metadata caches scoped to that selector.
Metadata selected in one host cannot authorize types in another host. Custom hosting adapters use
`InfoCarrierServerEndpoint.CreateEnvelopeServer` to retain the selected server, serializer, and
host codec services. There is no parameterless selector, codec factory, or global default selector.
Built-in codecs use ordinary `TryAddEnumerable` singleton registrations and are constructed by the
container. Existing direct serializer and dispatcher constructors retain their current-contract-only
behavior; multi-version hosting requires the injected selector.

Adding a supported contract requires its codec, frozen definitions when applicable, mappings, and
one built-in registration entry. Shared dispatch does not acquire another version branch.
Because historical versions map directly to the live model, an incompatible live-model change can
still require changes to historical mappings. This separation does not promise immutable adapters
or semantic compatibility for arbitrary future changes.

### Amendment 2026-11-03: abandon both single-representation trials

The owner grouped and abandoned both attempts to retain only one contract representation:

1. **Drop JSON, keep frozen C#.** Mapping compilation checks C# assignments, not serialized names,
   discriminator values, enum numeric assignments, optional-member omissions, defaults, or positional
   codec layout. Attributes need a checker; they do not extend ordinary compiler coverage. Frozen V3
   types also do not replace a protected reference for successive releases sharing live V4. This was
   a design/source review, not a runtime trial. No replacement checker was implemented.
2. **Drop frozen C#, keep JSON.** NJsonSchema 11.6.1 did not generate equivalent V3 contracts from
   the existing catalogue. The measured failures and remaining customization costs are recorded below.

Keep complete committed historical C# definitions, handwritten mappings, and protected JSON
descriptions with the existing structural checker. C# remains the authored contract; JSON records
covered effective serialization facts for historical comparison. Neither replaces semantic testing.
The [evaluation record](plans/v11/wire-migration-research.md#15-abandoned-single-representation-trials-2026-11-03)
preserves each proposal's evidence level, failure reasons, limitations, and conditions for reconsideration.

The trial did not produce equivalent V3 contracts. Definition/union handling failed or lost typed
variants; generated request types changed byte validation, nullable enums, defaults, and handling of
unknown fields. A conventional inheritance control generated string discriminator `"0"` where V3
requires numeric `0`. Enabling C# `required` corrected missing-field checks but did not address those
other differences. Compilation and a simple round-trip were therefore insufficient acceptance tests.

Remove the experiment command, probe, and package reference rather than retaining unused tooling.
Reconsider either approach only with a concrete replacement addressing its recorded counterexamples
and a demonstrated reduction in maintenance cost. Strong typing, attributes, a new generator release,
or a generic source-generation claim alone does not justify repeating these trials. This amendment
does not abandon the validated protocol 3-to-4 migration.

## ADR-009 — Test backends: SQLite in-memory as the relational tier — LOCKED (2026-08-01)

**Context.** [`ci-cd.md`](ci-cd.md) mandated Docker SQL Server as *the* realistic backend and
explicitly rejected LocalDB. Meanwhile EF Core's InMemory provider — the only backend built —
**cannot test transactions at all**: it registers `TransactionIgnoredWarning` with
`WarningBehavior.Throw` (`src/EFCore.InMemory/Extensions/InMemoryDbContextOptionsExtensions.cs`).
Requirements §2.9 (transactions) and §2.2 (SaveChanges, FK enforcement, store-generated values)
are therefore untestable on the current backend, and the documented alternative costs a
container on every developer machine and CI run.

**Decision.** Three test backend tiers:

| Tier | Backend | Scope | Cadence |
|---|---|---|---|
| **A** | InMemory | Query semantics, fast iteration | Every run |
| **B** | **SQLite in-memory** | Transactions + savepoints, FK enforcement, constraint violations, store-generated keys, relational type mapping | Every run |
| **C** | SQL Server (Docker) | `rowversion` concurrency, computed columns, sequences, TPT/TPC, NTS spatial Z/M | Nightly / on-demand |

**Rationale.** A backend store in this architecture is ~30 lines
(`InMemoryInfoCarrierBackendTestStore`), so Tier B costs roughly 40 lines and runs in
milliseconds with no container. It unblocks SaveChanges and transaction coverage on every
commit and defers Docker to the cases that genuinely need SQL Server semantics. Tier C is not
cancelled — it is demoted from prerequisite to fidelity check.

**Consequences.** `SqliteInfoCarrierBackendTestStore` must hold one `SqliteConnection` open for
the store's lifetime (an in-memory SQLite database is destroyed when its last connection
closes). `ci-cd.md`'s "Docker SQL Server, NOT LocalDB" framing is superseded for Tiers A/B and
retained for Tier C.

**Supersedes.** The Docker-only backend strategy in [`ci-cd.md`](ci-cd.md).

### Amendment 2026-09-04 — Tier C is dropped as SQL Server and re-created as embedded Firebird

**The SQL Server tier above is dropped, not deferred** (2026-08-24, owner's decision;
[`plans/v10/roadmap.md`](plans/v10/roadmap.md), M7). What was withdrawn is a third *test tier* for
this repository, never support for the store: the server side is an ordinary EF application and
runs against whatever provider it references.

**Tier C now means embedded Firebird, and the letter is reused deliberately.** Do not read a
pre-2026-09-04 "Tier C" as this one; the row in the table above is the old meaning and is dead.

**Why a third tier exists again.** One capability, and it is the only one that justifies the cost.
SQLite has **no table-valued function and cannot be given one**: `Microsoft.Data.Sqlite` attaches
scalar delegates to a connection and exposes no `sqlite3_create_module`, so there are no virtual
tables and `SELECT ... FROM SomeFunction(...)` has no meaning. SQLite also has no `APPLY`. Between
them those two gaps are the whole of `UdfDbFunctionTestBase` that Tier B leaves red, and EF ships
that base for SQL Server only. Firebird has both: a *selectable stored procedure* is queried
exactly as a table-valued function is, and `LATERAL` has been in the engine since version 4.

**Why Firebird and not PostgreSQL.** PostgreSQL is the stronger store for this base on the
evidence — Npgsql adopts it and skips 2 tests, where Firebird's own provider skips 23 — but it is
a server process whose binaries are fetched at first run. **The constraint was no installation and
no container**, and Firebird meets it the way SQLite does: the engine arrives as a NuGet package of
native assets, one database is one file in the test output directory, and nothing is downloaded
during a run. The trade was measured, not assumed.

**Two things were measured before this was built, and both changed the decision.**

1. **The store does everything, including what Firebird's own EF provider marks unsupported.**
   A selectable procedure can be called with an argument from the outer table, both as
   `FROM a, proc(a.col)` and inside a real `LATERAL` derived table.
2. **The 14 "Not supported on Firebird" skips in that provider's suite are one SQL-generation
   defect**, not a store limit. `FbQuerySqlGenerator` wraps a plain table as
   `(SELECT * FROM "T") AS "t"` after `LATERAL`, because Firebird will not take a bare source
   there, and the same branch was never added for a function. `FirebirdLateralQuerySqlGenerator`
   in the test harness adds it, on the **server** half only. **Reported upstream as
   [FirebirdSQL/NETProvider#1277](https://github.com/FirebirdSQL/NETProvider/issues/1277) on
   2026-09-04**, with the repro and the suggested branch; delete the file when that lands.

**Scope, and it is narrow.** A base belongs to exactly one tier. Only a base that *needs* a
table-valued function or `APPLY` belongs here; everything else stays where its green already means
something. Running a base on two tiers is duplication, not coverage.

**Consequences.** The three community packages that carry the Firebird binaries are test-only and
must never appear in `src/`. `eng/measure.sh` needs no change, because the tiers are namespaces in
one project.

### Amendment 2026-09-10 — Tier D, a document store, and it proves a negative rather than adding coverage

**Tier D is MongoDB, embedded, and it exists for one claim** (#51): that this provider is not
relational-only. Tiers B and C were added to GAIN coverage, a base needing transactions and a base
needing a table-valued function. This one is a different kind of tier and the difference is the
whole design.

**It adopts NO specification bases and has NO compliance test, deliberately.** A
`MongoComplianceTest` scanning the core specification assembly would demand every base be adopted
against a document store, which is neither possible nor the point. If one ever appears here, it has
misread the tier. What lives here instead is a small set of tests whose green means something no
relational store can mean.

**`InMemorySmokeTest` already wrote this tier's brief and called its own evidence weak, by name:**
"WEAK EVIDENCE ON PURPOSE, and issue #51 says why: InMemory has no nested-document shape and no
translation refusals of its own, so it disagrees with a relational store about almost nothing. A
document-store tier is what would answer the question properly. This is the cheap half."

**Mongo2Go, not EphemeralMongo, and that is the same trade Firebird won.** ADR-009 rejected
PostgreSQL because its binaries are fetched at first run; the constraint was no installation and no
container. EphemeralMongo is the obvious package here and fails the same test, downloading `mongod`
into local app data. Mongo2Go carries the binaries inside its own NuGet package for win-x64,
linux-x64/arm64 and osx-x64/arm64, which is how Firebird qualified.

**A SINGLE-NODE REPLICA SET, NOT A STANDALONE.** The MongoDB EF provider wraps `SaveChanges` in a
transaction, and MongoDB has transactions only on a replica set. `MongoDbRunner.Start()` throws on
the first save; `MongoDbRunner.Start(singleNodeReplSet: true)` is required.

**ONE SERVER PER STORE, OWNED BY THE TEST CLASS, AND THE ALTERNATIVE WAS MEASURED FIRST.** Sharing
one `mongod` across the tier is cheaper on paper: startup is ~930 ms warm and each further database
costs ~108 ms, flat, against ~930 ms for each further server. It was still rejected. xUnit 2.x has
no assembly-level fixture, so sharing needs a static that is never disposed, which orphans a process
when a run is killed, and it reintroduces the class of bug that already cost this repository a
nine-test intermittent when a shared SQLite store's disposal raced a live one. Per-store, the class
that started the server stops it and there is nothing to get wrong.

**AND THE PREMISE OF THAT PARAGRAPH — THAT DISPOSAL WORKS — WAS WRONG, CORRECTED 2026-09-11
(#102).** "The class that started the server stops it, and there is nothing to get wrong" is exactly
what did go wrong. `MongoDbRunner.Dispose()` does not reliably stop `mongod`: a run of this tier was
measured finishing GREEN and leaving SIX live processes behind, and the next run then failed on data
the previous run had written. So per-class servers did not remove the orphan risk that argument was
weighing, they multiplied it by the number of classes, and the tier became intermittent the moment
it grew from four classes to six.

**The fixture now records which `mongod` its own start created and kills it if disposal did not.**
Identifying it is why starting is serialized: the only portable way to name a process a library
started is to diff the set before and after, and that diff means nothing while another thread is
starting one too. The price is one startup per class in sequence rather than in parallel, which took
this tier from about one second to about four; 13 consecutive runs then passed 28 of 28 with zero
orphans, loaded and unloaded.

**A SHARED SERVER WITH A DATABASE PER CLASS WAS TRIED FIRST AND DOES NOT ISOLATE, WHICH IS THE PART
WORTH RECORDING BECAUSE IT LOOKS RIGHT.** It is cheaper, it needs no process bookkeeping, and it
makes isolation a name this repository controls rather than a process it does not. Measured: six
fixtures on one server, each with its own uniquely named database, still saw each other's rows —
moving one class off a customer another class was writing turned a deterministic two-test failure
green. Per-class servers do isolate. **So on this provider a database name is not a substitute for a
process**, and the reason is not yet established; what is established is that the substitution fails.

**The cost of that choice is now LINEAR in the number of classes, and that is the correction of
2026-09-11.** This read: "bounded by CONCURRENCY rather than by tier size, which is what makes it
safe to grow. xUnit runs test classes in parallel, so N classes start N servers at the same time:
the wall clock is roughly one startup rather than N." That was true while starts overlapped, and
serializing them to make disposal enforceable ended it. Six classes now cost six startups in
sequence, about four seconds for 28 tests. **Memory is still bounded by concurrency** — a `mongod`
holding a test dataset uses about 150 MB, not the 7.6 GB its WiredTiger cache is configured for —
and the servers still run at the same time once started; it is only the starting that queues.

**So growth has a price per class now, and the number to watch is wall clock rather than memory.**
At roughly 600 ms a class this is affordable for a long time, and the tier is gated beside the
transport suite rather than inside `eng/measure.sh`, so it does not slow the measurement anything
else is judged by. Revisit if this tier ever reaches a few dozen classes.

**A PROJECT OF ITS OWN, for a reason R136 did not have.** `MongoDB.EntityFrameworkCore` requires
Entity Framework Core >= 10.0.11 and `src/` compiles against a 10.0.1 floor on purpose. In one
project central package management refuses the graph (NU1109), and forcing it would drag the whole
29,000-test suite onto a different EF Core patch than the product is built against. Keeping it apart
also gives the tier a second, unplanned virtue: it runs the product on a NEWER EF Core than it was
built with, which is the configuration a consumer is really in and the one that would have caught
the defect `10.1.1` fixed.

**It is gated with the transport suite and not by the spec ratchet**, for the reason that suite is:
it is expected green and adopts no bases, so folding its count in would inflate the ratchet's total
past what `test/known-failures.txt` was written against.

**It found a defect on its first run and that defect is fixed in the same change, which is the
argument for having built it** (#100). Updating an entity that owns nested documents lost them over
the wire, and a scalar update lost them silently, writing a document with the nested parts gone and
failing only on the next read. A server-side control performing the same updates directly against
MongoDB passed throughout, so the fault was never the store's.

**The same defect had already been solved once, for JSON columns** (C86, C87, C95): an owner that
is `Unchanged` never reaches `IDatabase.SaveChanges`, so `InfoCarrierDatabase.Expand` sends it
anyway. That machinery was bounded by `GetContainerColumnName()`, which is a RELATIONAL question,
and a document store answers it nowhere. The fix widens the bound to any owned type when the store
is not relational, and adds the direction the JSON case never needed: a ROOT being written pulls
its own document along, because writing a customer writes the whole customer document.

**It is gated on `UseNonRelationalServerStore()`, so a relational deployment sends exactly what it
sent before.** That switch already states the store is not relational and already decides which
queries the client will compose; it now decides how much of a document travels with a change. A
client pointed at a document store must set it, which was already true for queries.

### Amendment 2026-09-11 — the server half of #100, because the client half cannot be relied on (#102)

**The paragraph above is still true and is no longer the whole answer.** Gating on
`UseNonRelationalServerStore()` was the right bound for what the CLIENT sends. It is the wrong bound
for whether the DOCUMENT survives, and the two were read as one thing for a day.

**`Expand` can only send what the client's own change tracker holds**, which its own comment already
said about JSON columns: "an element the client never materialized is not here and cannot be." So
the switch is defeated two ways, and only one of them is a misconfiguration. A deployment that never
called it sends a bare root always. **A client that DID call it sends a bare root whenever the
application attached a stub** — `Attach(new Customer { Id = id, Name = name })` with one property
marked modified, which is how you update one field on a relational store without reading the row.
Both arrive at the server looking identical, and both would write a document with the nested parts
erased.

**So the repair belongs on the server, which is the half that can read the store.** A change set
that does not mention everything the model says the document can hold is completed by a keyed query
before the write. EF's own identity resolution is what makes that a repair rather than a clobber: a
tracked entity is never overwritten by a query, so the client's values win wherever the client sent
any, and a removed element stays removed because its `Deleted` entry is already in the identity map
under the key the query returns.

**The server is TOLD, through `AddInfoCarrierServerDocumentStore()`, and the alternative was
probed rather than assumed.** No store-agnostic API answers "is an owned type written inside its
owner's record". `Database.IsRelational()` is false for EF's in-memory provider too, and that store
gives an owned type storage of its own, so a sniff would buy a read per modified owner across all of
Tier A for nothing. The model says no more: dumping MongoDB's own model shows a document root
carrying `Mongo:CollectionName` and an owned type carrying **no annotation at all**, while
`IsOwned()` and `FindOwnership()` describe relational table splitting in exactly the same shape.

**The cost is one read, and only where something could be missing.** A change set naming every owned
navigation the model declares is written as it stands, which is what a correctly configured client
sends; an insert has nothing to preserve and a delete has nothing to keep, so neither is read. A
relational deployment registers nothing and is untouched, and the evidence for that is the
specification suite: 29,000 tests across three relational tiers, none of which registers it.

**And it refuses what it cannot repair**, which costs nothing because the refusal is reachable only
after the change set is already known to be incomplete. A root whose CLR type is shared has no
queryable set and a root whose key is not fully known has no comparison to make; neither can be read
back, and writing anyway is the data loss this exists to prevent. Both are unreachable for anything
shaped like a document root, which is what makes a throw safe rather than a hazard: it cannot fire
on a change set that named the whole document.

**Two test classes and a SECOND fixture**, which is the first time this tier has had one.
`IncompleteDocumentTest` runs the incomplete change sets against a server that declares itself;
three of its five tests fail without the registration, and the two that pass are the insert and the
delete the repair deliberately skips. `UndeclaredDocumentStoreTest` is the second fixture and exists
because **a repair that also hid a regression in the thing it repairs would be worse than no
repair**: its server declares nothing, so a client that stopped expanding fails there.

### Amendment 2026-09-13 — the harness is a shared project, and what MongoDB's own suite says about this tier

**The store-neutral half of `TestUtilities/` is `test/InfoCarrier.Core.TestUtilities` again.** R137
deleted that project because by then it had exactly one consumer, and a boundary that separates
nothing is ceremony. It has two: the spec suite and this tier. **That is R137's own criterion being
met rather than reversed**, and the older reasons for the split stay dead — there is no
`InfoCarrier.Core.Relational` package to keep off a compile line, and "nothing relational may be
named here" is a convention rather than a boundary.

**A shared PROJECT solves the version split; extracting it into one does not move the problem, and
the reason is worth stating because the opposite was argued first.** One project has one package
graph, so the harness compiles against one version of `Microsoft.EntityFrameworkCore.Specification.Tests`
— and it does not need two. It sits at the repository floor with no `VersionOverride`, and each
consumer runs it on whatever it resolves for itself. **.NET binds an assembly by name and a higher
version satisfies a lower reference, so compile-low/run-high works and the reverse does not**: built
at 10.0.11 the harness could not load in the 10.0.1 suite. The arrangement is not new here, which is
what settles it — `src/InfoCarrier.Core` is built at the floor and this tier already runs it at
10.0.11. **The floor is therefore a rule on that project and not a default.**

**Anything naming a store stays out.** The three tier classes and their backend stores, the
Northwind contexts and the relational client shell keep their homes, because moving one would put
its provider package on every consumer's compile line. That is the one piece of the pre-R137
reasoning that still holds, and it holds on cost rather than on principle.

**THE OFFICIAL MONGODB PROVIDER ADOPTS ZERO WRITE BASES, AND THAT IS THE STRONGEST EVIDENCE
AVAILABLE FOR HOW THIS TIER SHOULD GROW.** `mongodb/mongo-efcore-provider` has a specification-tests
project with folders for Extensions, Mapping, Metadata, Query and ValueGeneration. There is no
`Update` folder. Its whole write coverage is eleven hand-written files in
`FunctionalTests/Update/`, the largest of which is `OwnedNavigationPropertyCrudTests.cs` — nested
documents, which is exactly where #100 and #102 lived. **EF's own nested-document bases are all
reads**: every `OwnedNavigations` base sits under `Query/Associations/`. So hand-written write tests
here are not a shortcut taken for speed; they are what the reference implementation also had to do.

**Their adopted bases are large but they are MQL-assertion tests, and that purpose does not
transfer.** Their `AGENTS.md` states the pattern: override the upstream test, call it, then assert
the emitted pipeline with `AssertMql(...)` against a generated baseline. That is why
`NorthwindMiscellaneousQueryMongoTest.cs` is 187 KB. This provider emits an expression tree that
somebody else's provider translates, so there is no MQL to assert; the question Tier D asks is
whether the wire changed the answer.

**So the rule for picking a base here is the fraction of its tests that actually RUN on the store**,
not whether Microsoft ships it. A base whose tests are mostly overridden into "not supported"
teaches nothing about the wire.

**And the refusal of a compliance test above is NARROWED rather than reversed.** The 2026-09-10
amendment reads: *"It adopts NO specification bases and has NO compliance test, deliberately. A
`MongoComplianceTest` scanning the core specification assembly would demand every base be adopted
against a document store, which is neither possible nor the point."* The demanding kind is still
refused and that sentence is still right about it. **A compliance test with a named `IgnoredTestBases`
list is not the demanding kind**, and MongoDB's own `MongoComplianceTest` is the precedent: it names
every base it has not done, so the suite reports a denominator and a future EF base turns it red
until somebody classifies it. **If one is added here its ignore list means "not this tier's job"
where MongoDB's means "not yet done", and the comment must say so** — the mechanism is shared and
the vocabulary is not.

**Their isolation model is the opposite of this tier's, and it is the alternative we did not take.**
One process-wide server, parallelism disabled assembly-wide, a unique database per fixture and a
collection per test method from `[CallerMemberName]`, no teardown. Their own pitfall list names this
tier's #102 exactly: a fixed collection name collides across the suite and "the failure mode is
intermittent leaks". They can hold a static server because a container owns its lifetime; this tier
cannot, which is what the per-class server and the process reaping are for. Their shape trades wall
clock for bookkeeping and would also work; ours has 13 consecutive green runs behind it and stays.

### Amendment 2026-09-14 — Tier D adopts its first base, and the tier's own harness was the second cause

**The 2026-09-10 amendment said this tier adopts no specification bases. That is superseded.**
`OwnedNavigationsCollectionTestBase` is adopted, by the rule the 2026-09-13 amendment set: a base
earns a place here by the fraction of its tests that actually RUN on the store. Fifteen tests, ten
green untouched, five that the store itself refuses or answers wrongly — measured against the
server's own `DbContext` by `OwnedNavigationsServerSideControlTest`, not assumed. **The refusal of a
DEMANDING compliance test is untouched**, and so is the reason for it: this tier exists to prove
that the provider is not relational-only, and a scan insisting every core base be adopted against a
document store would misread that.

**A control has to assert what the base asserts.** The first version of that control asserted only
that the query did not throw. A store defect that returned three roots where the base expects five
then looked like this provider's, and nearly landed as one.

**THE ADOPTION SAT UNPUSHED FOR A DAY BEHIND A WHOLE-TIER INTERMITTENT THAT HAD TWO CAUSES, AND
FIXING THE FIRST DID NOT FIX THE RUN.** The first was a product defect, closed by #109. With it
merged the tier still failed 5, then 15, then 9. **The reading "it failed before because of that
bug" was wrong, and it was wrong in the cheap direction**: a fix that is genuinely correct can still
leave the symptom standing, so the run is the evidence and the explanation is not.

**The second cause was this tier's own process bookkeeping.** Tier D names the `mongod` it started
by diffing the process list before and after, which is sound only while nothing else is starting
one — hence a semaphore. `EmbeddedMongo` was extracted from `DocumentStoreFixture` on 2026-09-13 and
the original was left behind, giving the tier **two** gates. Each family serialized against itself
and not the other, a fixture's diff claimed a neighbour's server, and teardown killed a `mongod`
whose tests were still running. The signature is unambiguous once read: `An existing connection was
forcibly closed by the remote host`, with classes untouched by the new work among the casualties.

**A semaphore serializes the callers that share it.** `EmbeddedMongo` is now the only caller of
`MongoDbRunner.Start` in the tier, and its comment says so with the measurement. Four consecutive
whole-tier runs of 53 of 53, zero orphan processes, and the run time fell from 2m32s to 6s because
the old duration was almost entirely 30-second connection timeouts.

**The rule that generalises, and it is not about semaphores.** When an extraction's own comment
argues that a duplicate is dangerous, check in that commit that the duplicate is gone. This one read
*"two copies of process bookkeeping is two places to get the reaping wrong"* while the second copy
compiled twenty lines away. CLAUDE.md already requires a sweep when a decision is REVERSED; this is
the same failure at the moment a decision is CENTRALISED, and the sweep is the same.

### Amendment 2026-09-14 (second) — the whole family, and Tier D stops being exceptional in CI

**The amendment above adopted one base and kept four overrides. Both halves are superseded the same
day.** All six `OwnedNavigations` classes are adopted, the tier is 132 tests with 38 red, and there
are no overrides at all.

**RED IS INFORMATION HERE TOO, AND NOTHING ABOUT THIS TIER MAKES IT AN EXCEPTION.** That is ADR-004
and the oldest guardrail in CLAUDE.md, and it is not conditional on the backing store. The earlier
reading treated "Tier D is always green" as a policy when it was only an OBSERVATION — true while
the tier was hand-written tests, and untested the moment it adopted a specification base. The four
overrides are what the untested premise produced: each asserted what the store does, and one of them
asserted a count of three where the base says five, so the suite reported green over a wrong answer.

**A CONTROL ANSWERS WHOSE DEFECT IT IS. IT NEVER DECIDED WHETHER A RED IS ALLOWED.** Conflating
those two is the whole error, and it is easy to make because the control is real evidence and does
real work. `OwnedNavigationsServerSideControlTest` reproduces every one of the 38 against the
server's own `DbContext` with InfoCarrier out of the picture. That establishes the failures are
`MongoDB.EntityFrameworkCore`'s rather than this repository's — which is worth knowing and is not a
licence to make them green.

**AN OVERRIDE IS LEGITIMATE ONLY WHEN IT ADOPTS ONE THE REFERENCE PROVIDER ALREADY SHIPS, AND IT
MUST CITE IT.** CLAUDE.md already states this for SQLite: if EF overrides a test with
`ApplyNotSupported`, adopting that override is convergence with the reference provider. The Cosmos
argument used above does not reach, and the difference is worth stating because it looks like a
counter-example. Cosmos is EF's OWN provider and its suite is the place where that store's
capabilities are described. This tier describes no store; ADR-009 says it exists to answer whether
the WIRE changed the answer.

**THE UPSTREAM POSITION WAS CHECKED RATHER THAN ASSUMED.** MongoDB's `MongoComplianceTest` lists all
six `OwnedNavigations*TestBase` classes in `IgnoredTestBases`, under the comment *"Test bases added
in EF10+"*. **An ignore is not an override.** Theirs means "we have not run this base"; an override
would mean "we ran it and the store does X". So there is nothing to adopt, all 38 stand, and this
tier is running these tests against MongoDB when the official provider's own suite never has.

**TIER D IS RATCHETED AND MEASURED WITH EVERY OTHER TIER.** Its TRX joins the spec suite's in one
`eng/ratchet.sh` call and its project is in `eng/measure.sh`'s list; the step moved out of the fast
gate into the spec-ratchet job. `ratchet.sh` needed no change — it has taken several TRX since it
was written, against one baseline pair, and the comment saying that shape was kept "for the next
backing store" was describing this.

**ONE BASELINE, AND TIER D IS THE CASE THAT ARGUES FOR IT.** A separate `tier-d-known-failures.txt`
was considered and rejected. The argument for it was that a Tier D test cannot move into the spec
project, which is false in the way that matters: `OwnedNavigationsCollectionTestBase` is adopted in
Tier B *and* Tier D today, so deciding to host that family on one tier alone would move tests
between projects — precisely the "fix in one, break in the other" that `ratchet.sh` keeps a single
baseline to catch. The second argument, that the README badge would then depend on a `mongod`
starting, is weaker than it looked: a store that will not start is information, and the badge step's
own comment already says a badge frozen on the last green run is a badge that lies.

**WHAT THE 38 ARE, BECAUSE A COUNT IS NOT A CLASSIFICATION.** 31 are the store refusing a query.
2 are this tier's FIXTURE rather than the store — `RootReferencingEntity` is ignored because a
document store has no join for a root-to-root navigation, as EF's Cosmos fixture also does, and two
projection tests need that type. The remaining 5 are differences rather than refusals and are the
ones worth watching: a silent wrong count (three roots where five are correct, unreported and
belonging in `upstream-defects.md`), two `NullReferenceException`s projecting through a null
optional associate, and two where the store ANSWERS a query EF's own base wraps in
`Assert.ThrowsAsync` for EF issue #36400 — the control confirms that answer is correct, so those two
reds record EF's limitation rather than the store's or ours.

**The general rule, and it is not about MongoDB.** A gate that cannot express red creates pressure
to override, and the pressure is hardest to see when a principled-looking mechanism is already to
hand. Four overrides with a control behind each one looked like rigour. Give every tier a way to
record a red before giving it a way to adopt a base.

### Amendment 2026-09-15 — Tier D is green, and every override names its evidence

**The two 2026-09-14 amendments above left Tier D red and gated by a script. Both halves are
superseded for this tier.** It is the trial of `docs/test-policy.md`: a green suite, as
EF Core's own providers run, made stricter in traceability. Tier D is 234 tests and all pass.

**An override carries an attribute, and the attribute is both label and reference.** Its type says what
the store does — `StoreLimit`, `StoreDefect` with a section of `docs/upstream-defects.md`,
`StoreIssue` with a tracker key — and its arguments say where that is shown. Every Tier D reference is
a control test of a `Direct*` class, named by `typeof` and `nameof` so the compiler keeps it honest.
`OverrideAudit` fails the tier's own run on an override without a reason or disagreeing with its
control, and writes the audit. Each of its rules was shown to fail on a deliberate mistake first.

**No upstream reference exists for this family, and that was measured.** MongoDB's release tag
`v10.0.3` has no test that queries an owned collection; its two `SelectMany` refusals select from
`string[]`. The first classification cited them as "our shape", and it was wrong. The same pass
relabelled `GroupBy` from an issue to a limit, because `EF-149` groups a root set.

**The control changed from "fails where the store fails" to "asserts what the store does".** Where the
base swallows the store's exception, the test asserts xUnit's failure together with the store's own
type and text inside it, so it still goes red when the store changes. Two tests where MongoDB answers
correctly what EF's base expects to refuse (`dotnet/efcore#36400`) write the query out, and record why
as a `Deviation`.

**`eng/tier-d-control.py`, `test/tier-d-overrides.txt` and `test/tier-d-control-pending.txt` are
deleted.** Tier D stays in the ratchet at zero failures until the other tiers are converted.

### Amendment 2026-11-14: provisional Cosmos document tier, MongoDB retained

The owner authorized Cosmos implementation and full local and Linux CI validation using Podman
locally and Docker in CI. The choice of a permanent or temporary document provider remains open.
`test/InfoCarrier.Core.DocumentStoreTests` retains its MongoDB source, remains outside the solution,
and continues to reject direct builds. No unofficial MongoDB package is restored or executed.

The new `InfoCarrier.Core.CosmosTests` project uses Microsoft's official Cosmos 11.0.0 provider.
It runs the six owned-navigation specification families and direct Cosmos controls, plus document
writes, incomplete-document repair, named policy isolation, projections, generated keys, and failures.
Provider overrides cite the matching EF Core 11 Cosmos source. They do not reuse MongoDB outcomes.
The [validation record](plans/v11/cosmos-document-tier.md) describes scope and remaining limits.

The earlier MongoDB process-isolation findings remain scoped to that provider and its harness.
Cosmos uses a single externally managed emulator with a distinct generated database per fixture.
Database creation, mutation, and cleanup remain fixture-local; test collections remain parallel.
This introduces an explicit container-runtime prerequisite, accepted by the owner's authorization.
The same immutable emulator image is used with both runtimes.

The owner's later clarification on the same date keeps Cosmos in a Linux container on both test
hosts. Windows tests run directly on Windows and connect to Podman; Linux CI tests connect to
Docker. The tier uses the vNext emulator and adopts EF Core 11's same Linux-emulator aggregate
skips, with exact upstream references. The test host's operating system does not change the
database's limitations. No native Windows emulator is installed and no SDK query-execution
override is enabled. The earlier classic-image and query-mode experiments are superseded.

Document repair now reads into an isolated EF query tracker while retaining the application's
original context, provider services, connection, query filters, and transaction. The merge keeps
modified values, deleted entries, keys, and original concurrency values, and fills absent owned
entries and unchanged scalar values from storage. The previous assumption that an ordinary
tracking query would always materialize missing owned entries failed on Cosmos when the root was
already tracked. The earlier client and server document-policy switches remain required.

### Amendment 2026-11-14: all applicable official Cosmos tests through InfoCarrier

The owner explicitly expanded the provisional Cosmos tier beyond the six owned-navigation families:
"All applicable official tests through InfoCarrier." This supersedes the narrow document-tier scope
and the one-base-one-tier rule for this Cosmos work. It does not change the allocation of Tiers A-C
or restore MongoDB. Application behavior remains applicable even when Cosmos refuses a query.

The earlier reasons for avoiding duplication still apply to general specification coverage. They
do not satisfy this new goal: testing the application's behavior against the actual document provider.
Inherit shared specification tests where possible, reproduce meaningful Cosmos expectations with
exact references, retain official Linux-emulator skips, and explain each provider-internal exclusion.
Do not copy SQL baselines or replace behavioral assertions with successful no-op overrides.
An initial inventory or a passing subset does not establish completion of this expanded scope.

## ADR-010 — Projection split: boundary computed on the client — LOCKED (2026-08-01)

**Context.** Requirements §3: the server holds only the shared entity assembly, so it cannot
materialize anonymous types, client-only DTOs, or client-declared value tuples.
[`research-findings.md`](research-findings.md) §8 resolved this as *server-side* detection — the
server receives the whole tree, detects where server-unknown types appear, executes the
entity-typed portion. That was written before ADR-008 constraint 2 was implemented.

Step L1 (2026-08-01) turned the type allowlist on. Failures went **32 → 1,421 of 4,247**;
~1,305 of them are this milestone. The allowlist also changed what is *possible*: rejection now
happens inside `TypeNodeResolver.Resolve`, during deserialization.

**Decision.** The **client** computes the boundary, before serialization. It ships only
server-executable subtrees and evaluates the remainder locally against the materialized results.
`TypeAllowlist` is the shared definition of "server-known", so the two sides cannot disagree.
Design: [`projection-split.md`](projection-split.md).

**Rationale.** Server-side detection is not merely inconvenient under the allowlist, it is
excluded by it: a tree naming an anonymous type throws during deserialization, before the server
has an expression to analyze. Making the server tolerate unresolvable type names is exactly the
default-deny violation constraint 2 forbids, and would reopen the RCE surface L1 closed. The
client, meanwhile, already holds the tree as a live expression over its own `MemberInfo`s and can
simply evaluate the residual; the server could only describe the residual back, needing a
round-trip and a second wire vocabulary.

**Consequences.** The wire format does not change. `ServerQueryExecutor` does not change — if it
needs edits, the boundary was drawn in the wrong place. Projection lambdas are *rewritten* into a
`ValueTuple` carrier rather than cut, which is simultaneously the fix for correlated subqueries
and navigation reads (a cut answers `c.Orders.Count()` as `0`, silently) and the minimal-column
payload of requirements §3.3 (wire-protocol W1).

**Supersedes.** [`research-findings.md`](research-findings.md) §8, in placement only. Its
mechanism — execute the entity-typed portion, apply the projection locally, no tree surgery, no
new wire vocabulary — is retained.

**Amended 2026-09-15 — the remainder is a projection's, and anything else is refused. Not a
reversal: this records a guard that has been in the code, and in CLAUDE.md's guardrails, without
being written here.** *"Evaluates the remainder locally"* above was never unbounded.
`QuerySplitter.RejectClientEvaluation` runs between the boundary analysis and the split, and raises
EF's own `TranslationFailed` or `TranslationFailedWithDetails` for client-side work that is not the
reassembly of a rewritten projection — a `Where` over a client method is the plain case. EF's
contract is that client evaluation is legal only in the final projection, so a query this client
cannot send behaves as it does on every EF provider, instead of fetching the whole source and
filtering it here. `InMemorySmokeTest.A_filter_the_server_cannot_run_throws_rather_than_fetching_everything`
pins it.

**Written down because the test overhaul needed a decision to cite**
([`test-policy.md`](test-policy.md)). Two kinds of specification override follow from
this ADR and carry `[InfoCarrierDesign("ADR-010")]`: a test EF's InMemory provider answers by
evaluating in .NET, which is refused here as EF's relational providers refuse it; and a test a
relational provider refuses to translate, which is answered here because the part it cannot
translate is a projection this client reassembles, or runs after one on the rows it returned.

### Amendment 2026-10-06 — backend parity is scoped to transportable shared helpers

The 2026-09-15 phrase "anything else is refused" does not impose one store's translation rules
on every client-only projection. The owner's explicit public-and-registered helper boundary in
ADR-008 now governs parity. Existing refusal of client filtering remains binding. Own tests record
unregistered constructor ordering, private JSON indexing, and set operations over private projection
helpers as observed local behavior, not promises to match a backend that cannot receive those
helpers. Registered public equivalents follow the existing server path and the actual provider's
decision. No new server expression vocabulary or security exception is introduced.

### Amendment 2026-11-03 — explicit client evaluation in version 11

The owner selected [issue #220](https://github.com/azabluda/InfoCarrier.Core/issues/220),
superseding the 2026-10-06 exception for implicit local row decisions. Version 10 behavior stays
on its release line. Version 11 rejects implicit local filtering, ordering, grouping, joins,
distinctness and equality, including set operations. Eligible final projection construction,
safe internal carriers that keep operators on the server, and explicit execution after
`AsEnumerable` remain supported.

The earlier reasons were reviewed. Client-only types still cannot cross the transport boundary;
that requires registration or explicit local execution rather than a hidden execution-location
change. Avoiding blanket rejection before carrier rewriting remains necessary: safe tuple rewrites
and projection pushdown must finish before checking the remaining client operators. The previous
235-test regression explains that placement, not a continuing permission for implicit local grouping.
Backend parity for registered shared types remains binding, including ordinary translation refusals.
There is still no automatic local retry after server refusal and no wider allowlist inference.

The focused SQLite null-component group-join control returns counts `[0, 1]`. The version 10-style
local path returned `[1, 1]` after two source reads, including an unused column. Registration
preserves the backend counts and excludes that column. Version 11 rejects the implicit path before
database work; explicit local execution retains .NET equality. Existing whole-table grouping and
two-source join tests were observed passing with their former transfer expectations before changing
them to assert refusal without database commands.

The migration diagnostic identifies the operator and names `AddAllowedTypes`, `AddAnonymousShapes`,
shared client/server configuration through `ConfigureShared`, query rewriting, and `AsEnumerable`.
Registration permits transport; the backend decides translation. This is a client planning change
and requires no new wire contract. A converter cannot repair arbitrary work an older client has
already executed locally.

Coverage review on 2026-11-04 identified obsolete success-path diagnostics for unregistered
grouping and join keys. Those operators now fail before split logging. Remove the collector,
its logging definition and its event metadata; keep the ordinary split event for eligible
client work. This also removes the allowlist parameter from the logging extension. These are
version 11 diagnostic API changes, not changes to the version 10 release line.

The remaining coverage losses were reachable paths. Focused SQLite tests exercise deferred
entity identity reuse across two overlapping projected sources, descending composite ordering
under `Last` with a final client projection, paging before `First`, a terminal over two
projected sources, and client code inside an instance receiver.
They check identity, backend results, server ordering and row limits, unused-column exclusion,
and the specific translation diagnostic without database work. Keep these paths.

## ADR-011 — Transparent identifiers are re-carried, not reassembled — LOCKED (2026-08-02)

**Context.** `from c in cs from o in c.Orders … select c` contains no anonymous type that the
caller wrote; the C# compiler inserts a *transparent identifier* so later clauses can still see
`c`. [ADR-010](#adr-010-projection-split-boundary-computed-on-the-client-locked-2026-08-01) treats an anonymous type as a type boundary, which is right for a
projection the caller asked for and wrong for compiler plumbing: every operator above the
identifier falls to the client, taking 36 of the 111 remaining failures with it — 16 of them
wrong answers rather than refusals, because a left join's `DefaultIfEmpty()` yields `null` and
LINQ-to-Objects throws where SQL propagates.

An earlier attempt to defer the client-side reassembly and push operators back below it measured
**91 → 383** and was reverted.

**Decision.** Two transformations on the client, before the boundary analysis
([`transparent-identifiers.md`](transparent-identifiers.md)):

1. **Mirror EF's `TryFlattenGroupJoinSelectMany`** — `SelectMany` over `GroupJoin` becomes a
   single `Join`/`LeftJoin` with no identifier at all, including EF's own guard against
   correlated collection selectors.
2. **Re-carry surviving identifiers in a `ValueTuple`, with no client reassembly.** The
   identifier is plumbing no caller observes, so there is nothing to rebuild; member reads
   become slot reads and the chain stays server-side.

Two guards are binding: **no slot may hold a sequence**, and a rewrite is **kept only if
re-analysis shows it strictly increases what ships**.

**Rationale.** The flattening is EF's own, at `QueryableMethodNormalizingExpressionVisitor.cs:566`
— proven, and positioned where we cannot reach it (inside `CompileQuery`, which on the server
follows a deserialization that cannot happen). Mirroring it beats inventing one. The sequence
guard is the precise cause of the reverted attempt's failure: a grouping in a slot makes
`t.Item2.DefaultIfEmpty()` ask SQL to navigate out of a projected tuple into a correlated
collection. The verification guard is what makes a wrong rewrite cost nothing.

**Consequences.** This refines ADR-010 rather than reversing it: an anonymous type the *caller*
wrote is still a boundary. Only compiler-generated identifiers are re-carried. Server-ok remains
a type property and not a translatability property, so the guards reduce risk without removing
it — which is why each phase is measured separately and reverted if it does not pay.

### Amendment 2026-10-07 — bounded anonymous data descriptors

The owner selected the bounded generated-shape protocol after the
[measured investigation](plans/v10/anonymous-shape-investigation.md), superseding the anonymous-data
representation clauses of ADR-010 and ADR-011. Boundaries remain client-computed. Custom behavior,
unregistered application types, private helpers, and unsafe reflection signatures remain governed by
the existing registration and client-evaluation rules.

Reasons reviewed: the server still lacks client assemblies, but can generate immutable data classes
from validated descriptors without loading those assemblies. Default-deny resolution still holds:
only the fixed server factory's classes are admitted, and every component must clear the existing
allowlist. Names, property order/types, and constructor/member mappings are necessary; a Boolean
anonymous marker cannot reconstruct them. Tuple replacement loses diagnostic names and a nine-member
join's server execution, as the investigation demonstrated. Avoiding a compiler dependency and
reflection invocation admission remains binding. No captured statement baseline is committed.

Protocol major 2 carries ordered anonymous members and opaque original-definition tokens in TypeNode.
The server emits fixed getters, a data constructor, structural equality/hash methods and formatting.
It never executes client code from metadata. The original client types are remembered per exchange
and reconstructed by the existing value mapper; generated runtime identity is not original identity.
Both arbitrary CLR names for anonymous classes and raw names of generated classes are refused,
including inside mixed generic descriptors. Old peers refuse the incompatible envelope version.

Bounds are 32 members, 128 characters per name, 64 shapes per exchange, type depth 16, and 4096 type-generation
attempts per server process. Types are reused under a locked cache and generation refuses at the
process ceiling. The hard ceiling bounds emitted code even if provider caches retain types; collectible
assemblies alone are not an unloading guarantee. Deployments must still bound request bytes and callers.

The tuple and custom projection machinery remains for types without descriptors or client-only
operations. Anonymous data that clears the boundary follows the backend's actual translation and
refusal behavior. This supersedes the earlier claim that every caller-written anonymous type is a
boundary, not the obligation to reconstruct results and preserve entity identity on the client.

### Amendment 2026-10-08 — trusted structural catalogs

The owner selected trusted server registration for
[issue #212](https://github.com/azabluda/InfoCarrier.Core/issues/212), then approved anonymous
prototype syntax. Only trusted catalog construction can emit fixed replacements, before requests
execute. Requests match registered structures and cannot spend generation capacity. Member names,
order, nested structures, component descriptors, model names, and actual runtime component identities
remain binding. Compiler identity tokens are excluded from structural membership, so client and
server declarations need not share an assembly or build. Component permissions remain independent.

`AddInfoCarrierAnonymousShapes(params object[] shapes)` snapshots prototype types and composes
repeated calls. Values are ignored. Named records retain `AddInfoCarrierAllowedTypes`. The catalog
uses the registered server context's model and is constructed during endpoint setup or in-process
server creation. Advanced hosts may construct complete model-bound catalogs explicitly.

Responses retain each original request identity within an exchange. Different original identities
for one registered generated structure in the same exchange are refused: silently merging them can
change equality and make response reconstruction ambiguous. Across exchanges they reuse one fixed
server type. Catalog entries are immutable; successful membership lookup caches are exchange-scoped
and bounded by the existing 64-identity limit. Permission checks are never cached. Unregistered
server shapes are rejected; this does not add an automatic client-evaluation fallback.

The [structural registration plan](plans/v10/anonymous-shape-structural-registration.md) records
implementation and evidence. This supersedes request-controlled generation and exact-template
catalog membership in the earlier draft while retaining the protocol and recursive limits.

## ADR-012 — A value-mapper seam for CLR types the wire cannot walk — LOCKED (2026-08-09)

**Context.** The wire's default handling of a non-primitive, non-entity value is a reflective
walk of its public readable members. That is right for an anonymous type, a record or a DTO, and
it is *destructive* for a type whose members are computed. Two instances are already in the
suite, and neither is hypothetical:

- **`NetTopologySuite.Geometries.Geometry`** exposes `Boundary` and `Envelope`, both of which
  return geometries. C9 mapped geometries as scalars, let one travel, and the walk recursed until
  **the stack overflowed and the test host aborted** — the one outcome this repo holds to be
  worse than any number of red tests.
- **`System.Net.IPAddress`**, whose `ScopeId` throws `SocketException` for an IPv4 address. B23
  diagnosed `Comparison_with_value_converted_subclass` in full and found no narrow route: sending
  such a scalar through EF's core `ValueConverterSelector` inside `PrimitiveCoercion.Coerce` fixes
  it and costs **381**, because `Coerce` is on every scalar path.

ICC v1 solved the first with an `IInfoCarrierValueMapper` chain the result mapper walked before
its own reflective handling, and kept NetTopologySuite out of its product assembly entirely by
registering the geometry mapper test-side (C12). v2 had no equivalent: `IDynamicValueMapper` is
the whole mapper, not a chain, so there was nowhere to register one.

**Decision.** A public `InfoCarrier.Core.ValueMapping.IInfoCarrierValueMapper` with two methods,
`TryMapToWire` and `TryMapFromWire`. Both return `bool` and **both may decline**. The chain is
resolved from DI — EF's internal service provider on the client, the server's own on the server —
and `DynamicValueMapper` consults it in two places only:

- forward, in `MapToNode`, **after** the primitive branch and **before** the collection and
  object-shape branches;
- reverse, in `Materialize`, **before** the scalar branch.

A claimed value travels as **one wire primitive** — a `string` or a `byte[]`, the forms
`ExpressionJsonContext` already registers — under a `TypeNode` naming its **original** CLR type.

**Rationale.** Declining is what makes this safe to add: with no mapper registered the two hooks
are loops that do not run, so nothing that does not opt in can change. Carrying the original type
on the node is what makes the reverse side able to find the mapper at all, and it keeps
[ADR-008](#adr-008-serializer-design-rlinqaqua-patterns-ef-metadata-driven-locked-2026-07-22-recorded-2026-08-01) constraint 2 intact — the type named is a mapped property type, which
`TypeAllowlist.ForModel` already admits, so no allowlist widening is implied and none was made.
**No wire-format change**: this adds no message, no node kind and no field.

The contract is stated in terms of the **CLR type alone**, deliberately. A mapper runs on both
halves, and the two halves' models are built by different providers — the standing hazard behind
B4's 106 failures. A seam that let either side consult a type mapping to decide would reintroduce
exactly that, so `declaredType` is what a mapper matches on and nothing else is offered.

**Consequences.** Spatial support stays *out* of the product assembly, as it was in v1: a WKT
geometry mapper is ~30 lines and belongs to whoever already depends on NetTopologySuite.
> **Amended 2026-08-11 (plan C89) — the provider now ships two mappers and registers them by
> default.** `IPAddressValueMapper` and `UriValueMapper` are in
> `InfoCarrier.Core.ValueMapping`, and `AddEntityFrameworkInfoCarrier` calls
> `AddInfoCarrierStandardValueMappers()`. A server builds its own service collection, so it must
> call that method itself — the method is public for exactly that reason, and a value mapped on
> one side only is worse than one mapped on neither.
>
> **Why these two and not the third.** Both are **BCL** types whose members throw for perfectly
> ordinary instances — `IPAddress.ScopeId` for an IPv4 address, `Uri.AbsolutePath` for a relative
> URI. An application that stores one has opted into nothing and should not have to discover this
> seam to make it work; leaving them out kept this ADR's sentence literally true while a real
> application failed, which is the wrong side of that trade. A **geometry** is still not shipped:
> it would put a NetTopologySuite dependency in this package for a type most callers never use,
> and v1 kept NTS out of its product assembly for the same reason. An application that wants one
> registers its own mapper beside the standard two — that is the documented route, and
> `InfoCarrierNetTopologySuiteValueMapper` in the test project is a worked example of it.
>
> `TryAddEnumerable`, so a repeated call does not put a mapper in the chain twice; the chain is
> consumed as an `IEnumerable<T>`, where a duplicate is visible.

Registration is the application's on **both** halves, and a value mapped on one side only will
fail asymmetrically — that is inherent, and it is why the interface documents it rather than
guessing a default. This is new public API and so is `ApiConsistencyTestBase`'s business; it is
also the general answer to "a CLR type the wire cannot walk", which is the shape B23 left open.

---

**AMENDMENT, 2026-08-17 (M9, plan J9). A value converter declared in the model is not a type
mapping.**

ADR-012's "CLR type alone" clause bars consulting a **store type mapping**, which the two providers
compute independently. B23 measured the cost of ignoring that at **381**: it sent scalars through
EF's core `ValueConverterSelector` inside `PrimitiveCoercion.Coerce`, which is on every scalar path.

A **value converter declared in the model** is not one. It is shared configuration, identical on
both sides by construction, and it is the same fact B12/C80 and J5 already require both halves to
agree about — J5's document seam exists precisely because *"where a key shape is decided by the
caller's own model configuration rather than by the store, the client has to reach the same answer
as the server"*.

A mapper may therefore be derived from a model-declared converter, **provided it is registered on
both halves and applies only where the reflective walk would otherwise fail.**

`ValueMapping.ModelConverterValueMapper` is that mapper. Two things keep it inside the amendment
rather than beyond it:

- **Symmetry is structural, not a registration rule.** It is built inside `DynamicValueMapper` from
  whichever model that mapper was given, so each half derives it from its own. Unlike an
  application-registered mapper it *cannot* be present on one side only.
- **It is last in the chain**, so an application that registers its own mapper for a type keeps
  first refusal, and the narrowing clause — model type not a wire primitive, provider type is one —
  keeps it off every path `PrimitiveCoercion` already short-circuits, which is where B23's breadth
  came from.

Measured on adoption: **15 → 14, 0 broken** across 22,672 tests.

## ADR-013 — The test project may reference `EFCore.Relational.Specification.Tests` — LOCKED (2026-08-11)

**Context.** ADR-004 adopts `EFCore.Specification.Tests`, the *core* spec suite, and the test
project referenced only that. Several bases this provider needs live one package along, in
`Microsoft.EntityFrameworkCore.Relational.Specification.Tests`, and the standing reading was that
"a non-relational provider has no business referencing" it. That reading priced two adoptions out
of reach: B3d/C10 put `AdHocJsonQuery` at *"626 + 322 lines of relational mirror and seven
abstract seeds only EF's relational classes implement"*, and there was no route at all to any
coverage of **writing** a JSON-mapped collection.

The reading confused two different things. This provider's **client** is not relational — but its
**Tier B backing store is** (ADR-009), and a spec base that describes JSON mapping is describing
what that store does. Mirroring such a base by hand is transcription with a chance of error, and
it is transcription of the very file the package already contains.

**Decision.** The **test** project references
`Microsoft.EntityFrameworkCore.Relational.Specification.Tests`. The **product** does not change:
`src/InfoCarrier.Core` referenced `Microsoft.EntityFrameworkCore.Relational` before this and
still references nothing else.

A relational spec base is adopted on the same terms as any other (ADR-004, ADR-009 Tier B) with
one extra test applied first: **does the base assume the *client* is relational?** Two outcomes,
both measured in C81:

- `ComplexCollectionJsonUpdateTestBase` — `UseTransaction` is `protected virtual`, so the
  provider supplies its own. Adopted, **18 of 18**.
- `JsonUpdateTestBase` — `UseTransaction` is `public void`, not virtual, and calls
  `facade.UseTransaction(transaction.GetDbTransaction())`. A derived class cannot replace it, and
  the client holds an `InfoCarrierTransaction` with no `DbTransaction` behind it. **142 of 142**
  fail on *"Relational-specific methods can only be used when the context is using a relational
  database provider"* before reaching anything the base is about. **Not adopted** — 142 identical
  harness failures are not information about this provider, which is the A70/A77 mistake in
  another costume.

**Rationale.** The package is reference material for a store this provider genuinely has, and the
alternative is hand-copying it. The non-virtual `UseTransaction` is a real limit and it is a
property of the *base*, not of this provider — recording which bases have it is cheaper than
rediscovering it.

**Consequences.** `AdHocJsonQuery`'s price must be re-derived before it is quoted again: B3d/C10
priced the *absence of this package*, and `AdHocJsonQueryRelationalTestBase` contains no
`ExecuteSqlRaw`, no `GetDbTransaction` and no `UseTransaction`. Also,
`InfoCarrierTestStoreFactory.CreateListLoggerFactory` now returns a `TestSqlLoggerFactory` — which
derives from `ListLoggerFactory` — because relational fixtures expose it through a non-virtual
cast. On a client with no database it records no SQL and nothing in this suite asserts any.

**Amended 2026-08-30.** The gate above reads as a binary — `protected virtual UseTransaction`
adopts, non-virtual does not — and three later adoptions (R11, R14, R19 in
[`plans/v10/archive/implementation-plan-post-10.0.md`](plans/v10/archive/implementation-plan-post-10.0.md)) measured cases where a
non-virtual `UseTransaction` did **not** put the base out of reach. The disqualifying condition is
narrower than "the base has a non-virtual `UseTransaction`": it is that **every route to the base's
coverage passes through a relational-only member with no `protected virtual` hook above it**.
Applied as a three-way test:

1. **A `protected virtual` method sits between the test bodies and the relational call** —
   `UseTransaction` itself, or a caller such as `ExecuteWithStrategyInTransactionAsync`. Adopt,
   overriding that method. `ComplexCollectionJsonUpdateTestBase` (above) and
   `NonSharedModelUpdatesTestBase` (R19): the latter's `UseTransaction` is non-virtual and calls
   `GetDbTransaction()`, but `ExecuteWithStrategyInTransactionAsync` is `protected virtual`, so
   overriding it hands `TestHelpers` a different enlistment and the non-virtual member is never
   reached. `Principal_and_dependent_roundtrips_with_cycle_breaking` passes because of it.
2. **The relational call is inline in some test bodies with no hook between it and the test.**
   Adopt anyway; those specific tests are unreachable and cost N reds, each recorded in
   `test/known-failures.txt`. `TableSplittingTestBase` (R11) costs two tests;
   `EntitySplittingTestBase` (R19) has `Can_roundtrip` green and only
   `ExecuteDelete_throws_for_entity_splitting` unreachable.
3. **Every test routes through the non-virtual member.** Not adopted. `JsonUpdateTestBase` (above)
   is this case at 142/142 — identical harness failures that say nothing about this provider.

R14 states the principle: *"it is not that a non-virtual `UseTransaction` disqualifies a base, but
that a base failing wholesale yields nothing. One use costs a test; 136 costs the base."* The
`JsonUpdateTestBase` decision (not adopted) and the `ComplexCollectionJsonUpdateTestBase` decision
(adopted, 18 of 18) are unchanged.

**Amended 2026-09-02 (R96) — a fixture may opt into a relational client test store.** The gate above
asks whether a base assumes the *client* is relational, and until now the only answer was no. A
second answer exists for one narrow case: several relational fixtures declare
`public new RelationalTestStore TestStore => (RelationalTestStore)base.TestStore;`, and any test
touching that property threw `InvalidCastException` — **25 of them, inside six bases already
adopted**.

`RelationalTestStore` splits in two. The **string half** — `ConnectionString`,
`NormalizeDelimitersInRawString`, and delimiters that already default to SQLite's — is harmless, and
it is the half those tests actually want. The **connection half** — `ConnectionState`,
`CloseConnection`, `BeginTransaction` — would reach the database directly, past the wire, and a
green from that says nothing about this provider. All three are non-virtual and all three read
`Connection`, which is `protected virtual`, so **overriding that one member governs every one of
them**.

So `RelationalInfoCarrierTestStore` exists beside `InfoCarrierTestStore`, identical in behaviour and
different only in shape, with `Connection` throwing. A fixture opts in with
`relationalClientStore: true`; everything else keeps the plain shell. Two classes rather than one
because `RelationalTestStore` derives from `TestStore`, and **per fixture rather than globally**
because a global answer would claim every fixture in the suite has a relational client, which is not
true — the opt-in list is the record of which bases needed it. Per fixture is also the finest grain
available: xUnit builds one fixture per test class.

**Measured both ways, and they agree.** Making the whole suite relational and opting in for the six
give byte-identical results: 25 `InvalidCastException` to zero, `failed` 198 and `total` 29183
unchanged, FIXED none, BROKEN none. `Connection` was never reached in either run, so nothing in this
suite wants a live connection and refusing one costs nothing. What the 25 become is 24 of R75's own
`FromSql` refusals — accurate where the cast was noise — and **one real defect the cast had been
hiding**, `TPHInheritanceQueryInfoCarrierTest.Casting_to_base_type_joining_with_query_type_works`.

**Written and parked in R77, landed in R96, and the reason for the delay is the whole point.** The
figures above are R77's own, measured on 2026-09-01 against a baseline of 198: the change bought
**no green test**, because everything behind the cast was `FromSql` and `FromSql` was refused. It was
parked on that basis - accurate information is worth having, but not on its own schedule.

**What changed is that `FromSql` is now supported behind an opt-in** (#60, R95). The cast is the
*first* blocker on 26 raw-SQL tests and the gate is the second, so neither half buys anything
without the other, and R96 lands them together. The fixtures that opt into a relational client store
are very nearly the fixtures that opt into raw SQL, which is not a coincidence: a base casts the
store to `RelationalTestStore` precisely so it can normalize the delimiters of a SQL string it is
about to run. **They are still two flags**, because they answer two different questions and a
fixture may want the first without the second.

**One base it must not be pointed at.** `AdHocQuerySplittingQueryTestBase` calls `CloseConnection()`
on the cast store, so it needs a live connection. What it tests — a connection dropping mid
split-query — has no meaning across this wire, and a green there would be manufactured.

**Amended 2026-09-13 — the grant reaches the shared harness, and only its core half does.**
`test/InfoCarrier.Core.TestUtilities` exists again and references
`Microsoft.EntityFrameworkCore.Specification.Tests`, because `TestStore`, `ITestStoreFactory`,
`ListLoggerFactory` and `TestHelpers` are what make it a harness rather than a helper library. A
reference is transitive, so ADR-009's Tier D now has that package too. **That is the intended
reach and it is the limit of it**: `EFCore.Relational.Specification.Tests` stays on the spec project
alone, where the relational tiers and `RelationalInfoCarrierTestStore` are, and nothing in the
shared harness names a type from it. The R136 sentence below — *"It is `TestUtilities/` now"* —
was true from 2026-09-03 until this date, and the half of that folder which names no store is a
project again. ADR-009's 2026-09-13 amendment says why.

**Amended 2026-09-03 (R136) — the two spec projects are one again, and the grant is unconditional.**
`test/InfoCarrier.Core.FunctionalTests` holds both tiers, `InMemory/` and `Sqlite/`. The R122
amendment below is superseded in its enforcement and unchanged in its substance: what it protected
was a compile-line separation that mattered while `InfoCarrier.Core.Relational` was a package, and
D3's supersession removed the package. Since R135 every client registers the relational half
unconditionally, so the thing the boundary prevented is now the ordinary case and was measured to
change no answer. **The reference this ADR grants therefore belongs to the one spec project.** The
tiers are still real and still about the backing store; they are a namespace rather than an
assembly. `RelationalInfoCarrierComplianceTest` narrows its two assembly-wide scans to the Tier B
namespace, because a compliance test written against one store's assembly has to be told which half
of a merged one it answers for. **R137 folded `test/InfoCarrier.Core.TestUtilities` in as well**,
for the same reason at one remove: with one spec project it had one consumer, and "the harness is
neither tier's property" stops being a statement about projects. It is `TestUtilities/` now.

**Amended 2026-09-02 (R122) — "the test project" is now one of three, and only one of them may.**
The spec suite split by backing store, as EF Core's own does:
`test/InfoCarrier.Core.FunctionalTests` is Tier A over InMemory,
`test/InfoCarrier.Core.Relational.FunctionalTests` is Tier B over SQLite, and
`test/InfoCarrier.Core.TestUtilities` is the store-neutral harness they share. **The reference this
ADR grants belongs to the Tier B project alone.** Tier A references neither
`EFCore.Relational.Specification.Tests` nor the `InfoCarrier.Core.Relational` package, and neither
does the shared harness, because a reference is transitive.

**The decision is unchanged and so is every adoption. What changed is enforcement.** The flags this
ADR describes — `relationalClientStore`, and the raw-SQL grant beside it — were per fixture, which
asks politely: nothing stopped a Tier A fixture from setting one, and a relational client over an
InMemory backend is the disagreement the seam exists to prevent (`architecture.md` §6a **D3**). A
project boundary does not ask. The flags remain, because they still answer a per-fixture question
inside Tier B; what they can no longer do is cross the tier.

**Two things it cost, both measured rather than argued.**

- **Seven Tier A fixtures implemented `ITestSqlLoggerFactory` and none of them needed to.** The
  interface exists in the relational specification assembly and was implemented solely to satisfy
  `RelationalComplianceTestBase`'s second assertion. Tier A is now checked by the plain
  `ComplianceTestBase`, which does not ask, and what the property returned was the *client's* log —
  on a client with no database, empty. Tier B's fixtures still implement it, and its assertion is
  green.
- **`SpatialQueryInfoCarrierTest` gave up `SpatialQueryRelationalTestBase` for the core base, and
  lost no test doing it.** That base is fourteen lines and **declares no tests**: its whole
  contribution is a `RelationalQueryAsserter` that calls `TestSqlLoggerFactory.OutputSql()` when an
  assertion fails, on a client that emits no SQL. It is listed in Tier B's `IgnoredTestBases` with
  that measurement, because adopting it there would need SpatiaLite for nothing it declares.

**The compliance gate is now two tests and both must be green.** `InfoCarrierComplianceTest` scans
the core specification assembly against Tier A; `RelationalInfoCarrierComplianceTest` overrides
`GetBaseTestClasses()` to scan the relational one against Tier B, so the two do not both claim the
core bases. Tier A's list of ignored bases names the **108 core bases adopted on Tier B**, generated
from the test's own output rather than written by hand, and an entry there is a claim that a
subclass exists in the sibling assembly. Missing: **0 on Tier A, 1 on Tier B** (`SqlQueryTestBase`),
which is the same 1 the single test reported before the split.

---

## ADR-014 — The comparison with plain EF runs live, and a slow run's output is never committed — LOCKED (2026-09-26)

**Context.** #167 compares the SQL this provider's server runs with what plain EF Core runs for the
same test. Its first design, `docs/sql-capture.md` on the branch `sql-capture` (PR #170), wrote each
test's statements into `<Class>.wire.sql` and `<Class>.direct.sql` beside the test class, committed
them, and asserted them in every normal run. Step H1 was built and reviewed before the owner stopped
it. A capture with `--filter` cannot update such files surgically, and the rules for merging and
pruning them kept growing. It was also the golden text that `docs/test-policy.md` rejected on
2026-09-16, when 580 copied `AssertSql` overrides were dropped, and two of that decision's three
reasons still held for text we captured ourselves: we would own the string and not the query, and a
wall of text argues for conformance every time it goes red. The spec said that rejection "stands"
without testing each reason against the new design.

**Decision.**

1. **The output of a slow run is never committed and never asserted by a normal run.** A slow run
   is an investigation. What is committed is our own minimal repro, a promise in
   `Sqlite/ServerSqlTest.cs` or a differential test in `ServerParameterizationTest`, seen red and
   then made green by the fix.
2. **#167 compares live, in one process.** A slow mode, switched on by an environment variable,
   runs each test twice: with plain EF, then through InfoCarrier, each side on a store of its own.
   `After` compares the two captures in memory: the normalized statements, their failure marks,
   their counts (a reader's reads, a non-query's rows), and the test's outcome.
3. **The InfoCarrier reasons of a test method agree with the comparison, both ways, per method.**
   If any row of the method differs, the method needs an `[InfoCarrierDesign]` or
   `[InfoCarrierDefect]` reason, and the slow run is red until it has one. If no row differs, such
   a reason is red too, as a suppression nobody needs. A store reason is not checked, because both
   sides use the same store.
4. **A defect that the slow run finds and a fix closes also gets a promise** that runs in every
   normal run, because the slow run protects only when somebody runs it.
5. **A normal run and CI do not change.** A nightly slow run in CI is a later option.

**Rationale.** Nothing is kept in sync, because the reference is computed in the same run, and so
`--filter` needs no rule at all. The reasons become an exact, checked statement of where this
provider differs from plain EF: a difference with no reason is red, and a reason with no difference
is red. A count is compared because each side has its own store, so it is stable, and because it is
the one signal of a read that plain EF never makes when the statement text is the same: the
prototype on `experiment/direct-baseline` found 54 such methods.

**Consequences.**

- `docs/sql-capture.md` and Phase H exist only on the branch `sql-capture`, and are superseded
  there. PR #170 is a draft. What goes forward from it: `CurrentTest` and its test framework (H0),
  the command capture (H1a), `SqlNormalizer` (H1b), `SqlCapture.Compare` and `SameStatements`, and
  `DeviationKind.SqlDiffers`. What does not: the files, the assertion against them, the folder
  check, and the compliance tests on files.
- **Running a test twice with a second set of class fixtures is not proven.** A spike on three
  classes decides whether this is built: a shared store (`NorthwindWhereQuerySqliteInfoCarrierTest`),
  a `NonSharedModelTestBase` class, and a class with transactions. If it fails, the satellite branch
  stays the investigation.
- `eng/ef-sql-compare.sh`, `eng/ef-sql-diff.py`, `ServerSqlLog` and its markers stay until the slow
  mode replaces them, and go in the same series that lands it.

### Amendment 2026-09-26 — the spike ran, and decision 3 reads only the reasons that claim a difference

**The consequence "running a test twice with a second set of class fixtures is not proven" is
closed.** The spike on `experiment/live-comparison` ran the three classes this ADR names, then the
whole of Tier B: `Passed: 19451, Failed: 0, Skipped: 155, Total: 19606` with the comparison
reporting only, and `Passed: 18907, Failed: 544` with it turning differences red. Every wire test
found its plain-EF run, and every one of the 35 suspects of `experiment/direct-baseline` was among
the differences. Phase H in `plans/v10/implementation-plan.md` is the order of work (archived since
2026-09-28 in `plans/v10/archive/implementation-plan-post-10.0.md`), approved by the
owner on the same day with this amendment.

**Decision 3 reads only an InfoCarrier reason whose `Deviation` carries `SqlDiffers`,
`AnswerNotRefusal` or `RefusedEarlier`, and never a skip.** It said until today that a difference
needs "an `[InfoCarrierDesign]` or `[InfoCarrierDefect]` reason" and that "if no row differs, such a
reason is red too". The spike found 6 methods red as a reason with no difference, and all 6 were
false alarms: two skips, whose empty body cannot differ; two `QueryWrittenOut` bodies, rewritten for
the transaction helper and not for any SQL; and a compliance test that runs no SQL. None of them
claims a runtime difference. A statement difference now needs `SqlDiffers`, and an outcome
difference one of the other two, which are the three `OverrideAudit` already calls this provider's
behaviour.

**The rationale still holds, and this is what keeps it exact.** It says the reasons become "an
exact, checked statement of where this provider differs from plain EF". A reason that claims a
difference the comparison can see is still checked both ways. A reason about something the
comparison cannot see, the test's own body or a harness detail, was never a statement about the
server's SQL, and checking it against the SQL made the check wrong rather than strict.

**Decision 2 covers the classes that run an EF specification base.** It said "runs each test
twice". This repository's own classes, `ServerSqlTest`, `SqliteSmokeTest`,
`ServerParameterizationTest` and the others, assert the provider directly and have no plain-EF
counterpart: in the spike their plain-EF run built an InfoCarrier client by hand and compared
InfoCarrier with itself. A plain-EF run that crosses the wire is red, which is how they were found.
The scope is Tier B; Tier C would need a Firebird plain-EF client, and Tier D has its own `Direct*`
controls.

**Two corrections of the decision's mechanics, measured in the spike.**

- **The comparison runs when the test's result arrives, not in `After`.** Decision 2 said "`After`
  compares the two captures", including "the test's outcome", which `After` cannot know. The
  comparison now runs where xUnit reports the result, and a pass it rejects is reported as a
  failure. `After` still closes the test, so a statement in the class's `DisposeAsync` belongs to
  no test.
- **A slow run writes no file** (owner, 2026-09-26: "file output adds no value"). Everything a red
  test has to say is in its failure message, in a fixed format that a person reads in the console
  and a script parses out of the console or the TRX. Phase H documents the format.

**What a count means is narrower than the rationale suggests.** Every one of the 35 methods that
differed only in a count was an artifact of EF's own `ReadCount`: `GroupBySingleQueryingEnumerable`
reads a group's first row through `RelationalDataReader.Read`, which counts, and the rest through
the raw `DbDataReader`, which does not, so plain EF reports 2 reads for a final `GroupBy` of 92
rows. The count is still compared, with a reader of our own that counts every `Read` in the slow
run only.

**Triage is deferred by the owner, and the slow run stays red until it happens.** No InfoCarrier
reason is added to make it green, including for the 22 methods whose query plain EF on SQLite
refuses and InfoCarrier answers.

### Amendment 2026-09-28 — the triage started, Tier C is compared, and `Other` covers a difference

Three changes to the amendment above, each made with the owner's yes on a branch that did not yet
hold it, and recorded here when that branch reached `main` (H6, H17 and H19 in Phase H of
`plans/v10/archive/implementation-plan-post-10.0.md`).

**The triage is not deferred.** The amendment above said "Triage is deferred by the owner, and the
slow run stays red until it happens. No InfoCarrier reason is added to make it green". The owner
reversed that on 2026-09-26, after the first family (H5) went through the loop: "slow reds don't
necessarily need to be attributed; the best way to deal with them is to fix the bug in prod". So a
red is a defect report first, and a reason is the fallback where no fix is possible. The methods
plain EF on SQLite refuses and this provider answers are the exception: aligning them changes what a
user gets today, so their cost goes to the owner before any code.

**Tier C is compared too** (2026-09-27). The amendment above said "The scope is Tier B; Tier C would
need a Firebird plain-EF client". That client is the Firebird provider with the server's own
correction to its SQL generator. Tier A stays outside: its store runs no statement, so the
comparison could see only an outcome that differs. Tier D keeps its `Direct*` controls.

**Decision 3 also reads `DeviationKind.Other`, for a difference of either kind** (2026-09-27). The
amendment above said it reads only `SqlDiffers`, `AnswerNotRefusal` and `RefusedEarlier`. Eight
methods differed in ways none of the three describes; such a difference is now stated in the
reason's `DeviationNote`, which the audit requires with `Other`. The reverse half does not read
`Other`, because `Other` also describes a body that differs from upstream's while running nothing
different.

### Amendment 2026-11-21 — Cosmos query comparison

The owner approved comparing actual Cosmos reads directly and through InfoCarrier, using the
same optional live-comparison mechanism. The reasons for rejecting committed baselines still
apply: the queries belong to upstream, regenerating expected strings can conceal a regression,
and captured output must not become a second maintained artifact. This extension keeps all three
protections. A normal run does not replay the inherited suite.

Cosmos query, association, read-item, JSON, owned, inheritance, ad-hoc, and raw-query fixtures use
separate generated databases for the two executions. Diagnostic events capture executed query
text, container identity, partition selection, and point reads. Parameter names are canonicalized;
JSON property names and literals remain significant. This does not provide relational reader
counts, Cosmos request charges, or write-command comparison. Test assertions still check results.
Changed behavior requires the existing typed deviation attributes, with an explained reason.
The optional GitHub workflow can select Cosmos separately or run all three store comparisons.

### Amendment 2026-11-29: automatic comparisons for ready pull requests

The owner approved automatic comparisons for relevant pull requests once they are ready for review.
This changes decision 5's original manual-only scheduling boundary. It does not change normal test
semantics or add a required merge check. SQLite, Firebird, and Cosmos run independently after relevant
product, specification, shared test infrastructure, dependency, or comparison-workflow changes.
New updates replace older automatic runs. Returning a request to draft cancels active comparisons.
Drafts retain manual execution, as do investigations of selected stores and exact revisions.
No main-push or nightly trigger is added. Documentation and artwork alone do not select a request.
Native path filters examine the full pull-request diff, so an update containing only documentation
can still rerun a request that already changes product code.

The reasons for the earlier output and review rules still hold:

- The inherited query remains upstream's scenario. Automatic scheduling does not make us its owner.
- Regenerating expected output could hide a regression. Comparisons continue to compute their reference live.
- Captured output must not become another maintained artifact. Results remain temporary workflow evidence.
- A difference needs diagnosis. A failed comparison stays visibly failed, but it remains optional for merging.
- Confirmed product defects need fixes and normal regression tests. Accepted differences retain explained typed reasons.

There are no committed query-output baselines and no unconditional success wrapper around comparisons.
