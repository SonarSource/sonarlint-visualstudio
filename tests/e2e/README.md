# Extension E2E test

The standalone and connected-mode E2E jobs each run on two Visual Studio Community
versions, using images built from `ci-ami-images` master and promoted to these stable runners:

| Target | Visual Studio Community | Runner |
| --- | --- | --- |
| Current product-build version | 18.12.12405.243 | `warp-custom-sonarlint-visualstudio` |
| Earliest supported version | 17.0.31903.59 | `warp-custom-sonarlint-visualstudio-vs17-0-0` |

Both jobs use a version matrix with `fail-fast: false`, so a failure on one target
does not cancel validation on the other. Each job and target runs once after every
successful push build on `master`. PR builds run them automatically only when the
PR changes `.github/workflows/extension-e2e.yml` or anything under `tests/e2e/`, or when the
PR has the `e2e-all` label. Adding the label starts the `Extension E2E on label` workflow, which
calls Build for the PR and runs the E2E jobs; pushes to the PR then keep running them from its own
Build workflow while the label is set. Adding any other label only produces a skipped
`Extension E2E on label` run, and the `Build` check of the PR is never replaced.
They can also be enabled explicitly when manually dispatching Build on a PR branch.

## Scenario

The test installs the signed VSIX that the same workflow run published to repox
(`sonarsource-public-qa`, or the `sonarsource` virtual repository once master promotion has moved it,
at the run's four-part version) into a unique
experimental IDE profile. It does not download an older package or rebuild the
extension.

1. Verify the actual IDE product/version and supplied VSIX identity.
2. Install the VSIX and verify its installed manifest in the requested profile.
3. Open the C# fixture through DTE and wait for the Sonar S1481 messages for
   both `e2eUnused` and `e2eRemaining` in the sample file, then check they are
   reported on lines 5 and 6. The file is opened only once Roslyn has loaded its
   project, because a file analyzed earlier gets no issues until edited (SLVS-3127).
4. Delete line 5 (`e2eUnused`) through the IDE editor and save the document.
5. Check that its declaration is gone from disk and its finding stays absent
   for five continuous seconds while exactly one `e2eRemaining` finding stays
   visible, now on line 5. A failed or rejected Error List read restarts that
   stability window.

Each matrix target performs one installation and one test execution, with no
repetition loop. `TreatNoTestsAsError=true` fails the job if no tests are selected.
The five-second absence check is part of that single execution.
Compiler unused-variable warnings cannot satisfy the Sonar-message assertion.
Other unrelated diagnostics may remain. This exercises native IDE/DTE behavior;
it does not validate foreground/pixel rendering or a connection wizard.

## Connected mode

`ConnectedModeE2ETests` (`TestCategory=ConnectedModeE2E`) runs as its own job with
the same triggers, in parallel with the standalone test and on the same signed VSIX.
It checks that the installed extension applies a bound server's quality profile.

The test starts a disposable SonarQube Community Build 26.7 on loopback, using the
[Orchestrator](server/src/main/java/ConnectedServer.java) launcher (Orchestrator
6.4.4.4797, JDK 21). `SonarQubeServer` starts the launcher the same way the product
starts SLCore (`java -classpath … MainClass`) and stops it when the test ends.

1. **Server setup:** the launcher creates a project and restores the C# quality profile
   [`csharp-cognitive-complexity.xml`](server/src/main/resources/csharp-cognitive-complexity.xml)
   for it, with Orchestrator's helpers, as sonarlint-core's ITs do. The profile activates only
   `csharpsquid:S3776`, with `threshold=1`; S1481 is off. Change the rules there, not in code.
2. **Before binding:** the `Fixture/ConnectedMode` sample (the standalone sample plus
   two nested `if`s) shows both S1481 findings and no S3776 finding.
3. **Binding:** the test runs the extension's hidden E2E commands through DTE. One adds
   the connection with the server's token, the other binds the open solution. They call
   the same services as the Connected Mode dialogs, so the extension validates the token
   and writes the connection, credential and binding itself. The dialogs are not automated.
4. **Bound analysis:** the sample must then show exactly
   `Refactor this method to reduce its Cognitive Complexity from 3 to the 1 allowed.`
   at line 3, and no S1481.
5. **Edit:** removing the nested `if`s through DTE must clear S3776, and S1481 must
   stay absent for five continuous seconds, although the unused variables remain.

Server APIs only arrange the fixture; the analysis comes from the installed extension.
SonarQube Cloud and enterprise/taint rules are not covered.

The E2E commands are hidden and disabled unless `SONARLINT_INTERNAL_E2E_COMMANDS=true`
is set for the IDE process and it is an experimental instance started with
`/RootSuffix ExtensionE2E...`, as `VisualStudioSession` does. They drive the dialogs' view models the way the dialogs' buttons
do. `VisualStudioSession` sets that variable, and `SONARLINT_INTERNAL_TELEMETRY_DISABLED=true`
so the extension does not enable telemetry in SLCore, for every IDE it launches. A command that has not finished after five minutes fails the test instead of
hanging it.

The repox credentials are passed only to the launcher and removed from the test
process before any IDE starts. The token is never written to evidence, and the
exported launcher and server logs are redacted. The test leaves the connection,
credential and binding it created in the Windows user's profile, so run it only on an
ephemeral CI account or a dedicated Windows account.

Ideas for further cases (see the sonarlint-core, -intellij and -eclipse connected
ITs): rule changes after binding, server exclusions, issue suppression, reconnect
and invalid tokens, and shared binding.

## CI integration

The Build workflow calls the reusable [E2E workflow](../../.github/workflows/extension-e2e.yml)
after its `build` job succeeds on a push to `master`, on a pull request that
changes the E2E workflow or `tests/e2e/` or has the `e2e-all` label (see `extension-e2e-label.yml`), or on a manual dispatch with the
`extension-e2e` checkbox enabled. The normal build and its
publication conditions are unchanged. E2E failures fail the workflow, but the
E2E job runs after publication and does not gate promotion or dogfood delivery.

The runner requires the Visual Studio Community build pinned in the E2E workflow, MSBuild/VSTest,
the .NET SDK and .NET Framework targeting packs. Each matrix entry declares its expected full build
as `vs-version`, which is passed to the harness as `E2E_EXPECTED_VS_VERSION`. The product is declared as
`E2E_EXPECTED_VS_PRODUCT`. Each job discovers the IDE once, using a minor-version range derived
from its expected version, and passes its path to the test as `E2E_VS_INSTALL_PATH`.
The harness independently checks that installation's exact build and product. Update it together with
the image's Visual Studio version when changing releases.
The test project targets .NET Framework 4.8; the fixture targets 4.7.2.
NuGet restoration is locked and IDE interop assemblies come from the target IDE.

## Run manually on a PR

In Actions, select **Build → Run workflow**, choose the PR's source branch,
and enable **extension-e2e**. This builds the selected branch and runs both E2E
scenarios on both Visual Studio versions against that run's signed VSIX. The branch
must contain these workflow changes. Manual dispatch is available once the workflow exists on the default
branch; it is not a rerun of the existing `pull_request` event.

Or use the CLI, replacing the branch name:

```sh
gh workflow run build.yml --repo SonarSource/sonarlint-visualstudio \
  --ref <pr-source-branch> -f extension-e2e=true
```

Leaving the checkbox off retains the usual manual build. Use an in-repository
PR branch that can run the normal Build workflow with its signing credentials.

## Evidence and failures

The `extension-e2e-vs<expected-IDE-build>` artifact is retained for seven days and contains a TRX
report plus `run-1/evidence`, including:

- Result/phase, actual and expected IDE versions, product and profile identity.
- Package SHA-256, package/installed manifests and extension-file inventory.
- Before/after Error Lists and the saved sample source.
- IDE activity, installer, cache/configuration and MEF diagnostic logs.

The connected-mode job uploads `extension-e2e-connected-vs<expected-IDE-build>`, with
the same session evidence under `evidence`, and redacted logs in `evidence/server-diagnostics`.

TRX attachments may duplicate canonical evidence. Installer success alone does
not prove deployment into the intended profile; manifest verification must pass
before opening the sample. Each phase has a bounded wait.

Profiles use a unique `ExtensionE2E...` suffix. The harness terminates only the IDE
process it launches. Profiles are retained for diagnosis; persistent runners
need scoped cleanup after investigation.

## Run locally

On Windows with the prerequisites above and permission to install a VSIX:

```powershell
# Copy the intended full build from extension-e2e.yml; do not infer it from the runner.
$env:E2E_EXPECTED_VS_VERSION = '<expected-four-part-IDE-build>'
$expectedVersion = [version]$env:E2E_EXPECTED_VS_VERSION
$versionRange = "[$($expectedVersion.Major).$($expectedVersion.Minor),$($expectedVersion.Major).$($expectedVersion.Minor + 1))"
$idePath = & "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe" -latest -products Microsoft.VisualStudio.Product.Community -version $versionRange -property installationPath
dotnet build tests/e2e/Extension.E2E.Tests.csproj -c Release -p:VsTargetVersion=2022 "-p:VisualStudioInstallPath=$idePath" -p:RestoreLockedMode=true
$env:E2E_VS_INSTALL_PATH = $idePath
$env:E2E_VSIX_PATH = 'C:\artifacts\SonarLint.VSIX-<version>-2022.vsix'
$env:E2E_EXPECTED_VS_PRODUCT = 'Microsoft.VisualStudio.Product.Community'
$env:E2E_RESULTS_DIRECTORY = 'C:\temp\extension-e2e\run-1\evidence'
dotnet test tests/e2e/Extension.E2E.Tests.csproj -c Release --no-build --no-restore --filter TestCategory=ExtensionE2E --logger trx --results-directory C:\temp\extension-e2e\run-1 -p:VsTargetVersion=2022
```

All five `E2E_*` variables are required and validated before the run starts.
Use a new results directory for every execution.

## Implementation

- `ExtensionE2ETests.cs`: MSTest scenario, fixture knowledge and assertions on
  an STA thread.
- `E2ESettings.cs`: reads and validates the `E2E_*` environment variables.
- `SampleFindings.cs`: Error List predicates for the sample, by file and message.
- `VisualStudioSession.cs`: scenario-agnostic driver: installation, isolated
  profile, fixture copies (optionally with a source variant), bounded and stable
  waits on the Error List, editor edits, running extension commands, configuration
  preparation and evidence collection.
- `ComMessageFilter.cs`: registered by the session, it retries temporary COM busy
  responses on the STA test thread for up to 30 seconds per call, then restores
  the previous thread filter at cleanup. Permanent rejections and unrelated COM
  errors are not retried by the filter; waits poll again after a rejected call.
  The harness records the busy-response count in `result.json`.
- `VisualStudioAutomation.cs`: attach to the launched process's DTE2 object and
  read its actual Error List and Sonar output.
- `Fixture`: sample solution/project and source template, copied to the attempt's
  isolated directory; `Sample.cs.txt` becomes `Sample.cs`. `Fixture/ConnectedMode`
  holds the connected-mode test's source variant.
- `ConnectedModeE2ETests.cs`: the connected-mode scenario.
- `SonarQubeServer.cs`: starts and stops the launcher, and exports redacted server logs.
- `server/`: the Orchestrator launcher (`pom.xml`, `ConnectedServer.java`), which also creates
  the test's project and restores its quality profile (`src/main/resources`), and the Maven
  settings, which read the repox credentials from the environment.

The VSIX installer targets the discovered instance (VS 17.0 by application path and SKU,
because its installer ignores `/rootSuffix` with `/instanceIds`) and unique profile. No loose
extension binaries or analysis responses are injected.
