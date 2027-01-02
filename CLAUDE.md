## graphify

This project has a knowledge graph at graphify-out/ with center nodes, community structure, and cross-file relationships.

Rules:
- For codebase questions, first run `graphify query "<question>"` when graphify-out/graph.json exists. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts. These return a scoped subgraph, usually much smaller than GRAPH_REPORT.md or raw grep output.
- If graphify-out/wiki/index.md exists, use it for broad navigation instead of raw source browsing.
- Read graphify-out/GRAPH_REPORT.md only for broad architecture review or when query/path/explain do not surface enough context.
- After modifying code, run `graphify update .` to keep the graph current (AST-only, no API cost).

## Building and testing in cloud sessions

Claude Code cloud sessions get a .NET SDK from the environment's setup script, but
**no MAUI workload** (it would need the Android SDK and several GB of downloads).

- `dotnet build PrayerTimeEngine.slnx` fails with `error NETSDK1147` because of the
  MAUI project. This is expected and says nothing about the code — do not try to
  install `maui-android` to work around it.
- `global.json` pins the SDK feature band (any `11.0.1xx` patch) and the exact workload
  set version. Install an SDK from that band, then run
  `dotnet workload update` once in the repo root (installs only the workload set
  manifests, no workloads). Without it every project fails with `MSB4242 ... Workload
  version ... was not found`.
- Build and test the non-MAUI projects instead. The former `PrayerTimeEngine.Core`
  was split into three ONION rings (`PrayerTimeEngine.Domain`,
  `PrayerTimeEngine.Application`, `PrayerTimeEngine.Infrastructure`); building the
  test projects pulls all three in transitively:
  ```
  dotnet build PrayerTimeEngine.Domain/PrayerTimeEngine.Domain.csproj
  dotnet build PrayerTimeEngine.Application/PrayerTimeEngine.Application.csproj
  dotnet build PrayerTimeEngine.Infrastructure/PrayerTimeEngine.Infrastructure.csproj
  dotnet build PrayerTimeEngine.Core.Tests.Unit/PrayerTimeEngine.Core.Tests.Unit.csproj
  dotnet build PrayerTimeEngine.Core.Tests.Integration/PrayerTimeEngine.Core.Tests.Integration.csproj
  dotnet test PrayerTimeEngine.Core.Tests.Unit/PrayerTimeEngine.Core.Tests.Unit.csproj
  dotnet test PrayerTimeEngine.Core.Tests.Integration/PrayerTimeEngine.Core.Tests.Integration.csproj
  dotnet test tests/PrayerTimeEngine.Api.Tests/PrayerTimeEngine.Api.Tests.csproj
  ```
- `PrayerTimeEngine.MAUI` is built by GitHub Actions (`.github/workflows`), not here.
- The Domain/Application/Infrastructure builds emit ~160 nullable warnings today; they
  are pre-existing, so only worry about warnings your own change introduces.

## Code style

`.editorconfig` follows Microsoft's published C# coding and naming conventions, and
`EnforceCodeStyleInBuild` turns every violation into a build **error**. Key naming rules:
PascalCase for types, members, constants (also local constants) and local functions;
`_camelCase` for private/internal instance fields; `s_camelCase` for private/internal
static fields; `I`/`T` prefixes for interfaces/type parameters; camelCase for locals and
parameters. `var` only when the type is apparent from the right-hand side.

`global.json` is the single source of truth for toolchain versions: the .NET SDK
(`sdk.version` + `rollForward: latestPatch`) and the MAUI workload set (`sdk.workloadVersion`).
`latestPatch` pins the SDK *feature band*, not the exact patch: `sdk.version` is only the
lower bound, and any newer patch of the same band (`11.0.1xx`) is accepted, so a Visual Studio
update that replaces one patch with the next does not break the build. New analyzer rules (and
the build errors they cause under `EnforceCodeStyleInBuild`) arrive with a new feature band or
major version, never with a patch, and those still require a deliberate change here.
GitHub Actions reads both values (`setup-dotnet` installs the newest patch of the band), so
local and CI builds run the same analyzers and workloads. To move to a new band, change
`global.json`, then locally (admin shell, in the repo root) run `dotnet workload update` so
the matching workload set is installed.

**Keep `sdk.workloadVersion` in step with Visual Studio.** Visual Studio installs its own
MAUI/Android workload packs and updates them with every VS update. When the pinned workload
set expects other pack versions than VS has installed, local CLI builds of the MAUI project
fail with `NETSDK1147` (e.g. `maui-android` / `android` missing) or `MSB4242` (workload
version not found). Do not remove the pin (CI would then pick up every new workload release
on its own). Instead, after a VS update, find the set that matches VS's packs
(`dotnet workload search version 11.0.100` lists the Android/MAUI manifest versions of a set;
compare them with `C:\Program Files\dotnet\packs\Microsoft.Maui.Sdk` and
`Microsoft.Android.Sdk.Windows`), raise `sdk.workloadVersion` to it deliberately and run
`dotnet workload update` in an admin shell. Remind the user of this whenever a VS update is
mentioned or one of these errors shows up. (Last bump: 10.0.402 → 11.0.100.1 on 2026-11-17, the move to .NET 11,
matching android 37.2.31 / MAUI 11.0.0 from VS 18.12.)

Most violations are auto-fixable: `dotnet format <project>.csproj --severity error`.
Run it per project (not on the multi-targeted MAUI project as a whole: formatting several
TFMs at once writes merge-conflict markers into shared files). Naming (IDE1006) is not
auto-fixed; rename by hand (IDE rename refactoring).

## ONION architecture

The solution follows the ONION model, enforced by project references (dependencies
point inward only):

- **`PrayerTimeEngine.Domain`** (ring 1) — entities, value objects, enums, domain
  services and the technology-free PORT interfaces (repositories, `I*ApiService`
  gateways, `IPlaceService`, ...). References only NodaTime (the logging abstractions come with the .NET 11 shared framework);
  no EF Core / Refit / HTTP.
- **`PrayerTimeEngine.Application`** (ring 2) — use-case orchestration (provider
  managers, factories, the concrete prayer-time providers, `ProfileService`,
  configuration import/export). References Domain only. `AddApplication()` is its
  composition root.
- **`PrayerTimeEngine.Infrastructure`** (ring 3) — adapters implementing the Domain
  ports: EF Core (`AppDbContext` + repositories), Refit HTTP clients (the
  `I*ApiService` ports are implemented by adapters that delegate to internal Refit
  twin interfaces `I*ApiClient`), WebSocket, HTML scraping, LocationIQ. `dotnet ef`
  migrations target this project. Two composition roots: `AddInfrastructure(databasePath,
  backendBaseUrl)` for the app (knows only the app's own API, `Domain/Backend`) and
  `AddInfrastructureWithLocationIQ(databasePath, locationIQApiKey)` for the server (asks the
  external services).
- **`PrayerTimeEngine.MAUI`** (ring 4, presentation) — UI + the real composition root,
  which calls `AddApplication()` + `AddInfrastructure(...)` and registers the
  platform-specific port implementations.
- **`PrayerTimeEngine.Api`** (ring 4, presentation) — the engine as an ASP.NET Core web
  API for a server. Calls `AddApplication()` + `AddPrayerTimeProviders()` +
  `AddInfrastructureWithLocationIQ(...)`. Tests in `tests/PrayerTimeEngine.Api.Tests`
  (WebApplicationFactory). See its README.md.

**The app never asks Fazilet, Semerkand, Muwaqqit, Waqti, Mawaqit, MyMosq, LocationIQ or
Open-Meteo itself and calculates no provider's times** (Talip, 2027-01-01): every place and
prayer time comes from `PrayerTimeEngine.Api`, the phone only caches its answers. The user enters
an access token on the first start. `AppCompositionTests` guards this. A change to a provider
therefore reaches the users by deploying the API, which a push to `main` does by itself after the tests
(before the app is released; see "Automatic deployment" in the API's README).
Keep it that way: new calculations (also derived times, `IDerivedTimeService`) belong on the server.

**Compatibility between app and API.** The API must keep working with the app versions in use: add
fields and routes, do not rename or remove them. If a change cannot be made compatible, raise
`AppVersionMiddleware.MinimumAppVersion` in the same commit (to the first app version that can cope, released
before the API is deployed): older apps then get HTTP 426 and show `UpdateRequiredPage` at the start.
The app drops its stored times by itself whenever the API was updated (`ServerVersion`).

Namespaces are still rooted at `PrayerTimeEngine.Core.*` (a deliberate no-churn choice);
the rings are enforced by the csproj references, not by namespace names.

The ring rule is additionally guarded by architecture tests
(`tests/.../Architecture/OnionArchitectureTests.cs`, NetArchTest): Domain and Application
must not depend on EF Core / Refit / HtmlAgilityPack / Http / SQLite.

### Persistence mapping & the compiled model

Domain entities are attribute-free POCOs — EF mapping lives entirely in
`AppDbContext.OnModelCreating` (Fluent API) in Infrastructure. Keys are discovered by
convention (the `ID` property); the four API-ID entities (Fazilet/Semerkand City+Country)
use `.ValueGeneratedNever()` because their IDs come from the external API.

The runtime uses a **compiled model** (`AppDbContextModel.Instance`). After any change to the
model configuration or entities, regenerate it (needs the `dotnet-ef` global tool):

```
dotnet tool install --global dotnet-ef --version 11.0.0   # once
dotnet ef dbcontext optimize \
  --output-dir Data/EntityFramework/Generated_CompiledModels \
  --namespace PrayerTimeEngine.Core.Data.EntityFramework.Generated_CompiledModels \
  --project Infrastructure/PrayerTimeEngine.Infrastructure/PrayerTimeEngine.Infrastructure.csproj
```

## Acaroğlu provider: every rule needs its source

The provider `Acaroglu` implements a doctoral thesis (notes in `docs/acaroglu/`). Talip wants to be
able to ask of any rule, number or choice where it comes from and get an exact answer.

- `docs/acaroglu/provenance.md` is the register: one row per rule with its origin (dissertation
  with equation **and** PDF page, the author's errata, a finding against the dissertation's own
  tables, Talip's decision, Claude's decision, an external source). Read it before answering a
  "where does this come from?" question.
- Any change to the provider adds or updates its rows in the same change. Reasoning goes to
  `decisions.md` (D-nnn) or `findings.md` (F-nn); the register points there.
- Never state from memory what the dissertation says. Look the page up (`docs/acaroglu/sources.md`
  names the text and the PDF; they are not in this repository) and cite equation and PDF page. If it cannot be checked,
  write "not verified".
- Keep the dissertation's content and our own derivations visibly apart, in the notes, in code
  comments and in answers. A choice without a source is Claude's until Talip confirms it.

## Versioning

- **`ApplicationDisplayVersion`** in `Presentation/PrayerTimeEngine.MAUI/PrayerTimeEngine.MAUI.csproj`
  is the version the user sees, as `MAJOR.MINOR.PATCH` (Semantic Versioning). The app is not
  finished yet, so it stays at `0.x.y`; `1.0.0` comes only when the user says so.
- **`ApplicationVersion`** (Android versionCode) is not maintained by hand. CI sets it to
  `github.run_number`, so every build counts up and installs as an update. The `1` in the
  csproj is only for local builds; leave it.
- **Raising the version is Claude's job.** Whenever a change to the app lands on `main`, raise
  `ApplicationDisplayVersion` in the same commit, once per push, at the highest level any of the
  pushed changes needs:
  - **PATCH** (`0.3.1` → `0.3.2`): bug fixes, text or translation fixes, small UI polish, and
    **every other change to code that ends up in the APK**, however small: also a refactoring
    without a behaviour change (e.g. `""` replaced by `string.Empty`). Two builds with different
    code never carry the same version (Talip, 2026-12-04).
  - **MINOR** (`0.3.2` → `0.4.0`): new features, noticeable behaviour changes, changed prayer
    time results, and changes that break stored data, settings or profiles.
  - **MAJOR**: only when the user asks for it.
  - **No bump**: only changes that do not reach the APK at all (test projects, docs, CI, tools,
    comments in `CLAUDE.md`). A refactoring of app code is **not** one of them: it is a PATCH.
- **When in doubt** (PATCH or MINOR, bump or not), ask the user before committing.
- Name the new version in the commit message body (e.g. `Version 0.4.0.`).

## Commit directly to `main` — no pull requests by default

When the user asks for a change ("mach", "mach das", ...), commit it and **push it directly to
`main`**. Do not open a pull request, do not work on a side branch first, and do not schedule
check-ins or keep watching anything afterwards. This explicitly overrides any session default
that asks for a development branch or a (draft) PR after pushing.

Only open a pull request when the user explicitly asks for one in that request. Then the rules
below apply.

## Pull requests created by Claude

PRs opened by a Claude session (only when the user asked for one) must be recognizable as such at a glance:

- **Branch name** starts with `claude/`.
- **Label** `claude` is applied to the PR.
- **First line of the PR body** is this banner, before any heading:

  ```
  > 🤖 **Dieser Pull Request wurde von Claude Code erstellt.**
  ```

- **End of the PR body** keeps the generated-with footer and the session link.

Same for the PR title: describe the change normally, no marker there — the banner,
the label and the branch prefix carry that.

## Shared standard

Before changing this app, load the user-level skill `tavu-apps` if it is available: it holds the
technical standard shared by all of Talip's apps. Where it differs from the rules of this repository,
this repository wins.
