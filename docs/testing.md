---
title: Testing
description: Which test level to choose, which harnesses to use, what to fake and how to run one test.
---

# Testing

## Choose a test level

Test through the public entry point of the behavior. Then pick the level:

1. Integration test, the default for behavior that goes through SLCore (the backend) or through Roslyn analysis and its HTTP
   server. Harnesses exist in `src/SLCore.IntegrationTests` and `src/RoslynAnalyzerServer.IntegrationTests`.
2. Unit test, for Visual Studio-facing code (UI, editor, error list, commands, packages), for pure logic, and for error and
   edge paths that an integration test cannot trigger. There is no in-process Visual Studio harness.
3. Package test in `src/Integration.Vsix.PackageTests`, for what the built VSIX contains and for assembly identity and signing.
4. E2E test in `tests/e2e`, only for what needs the installed extension in a real Visual Studio. These tests are slow: do not
   add one for behavior a test above covers. See `tests/e2e/README.md`.

## Harnesses and fixtures

| Need | Use |
|---|---|
| Real SLCore and analyzers | `SLCoreTestRunner` in `src/SLCore.IntegrationTests/SLCoreTestRunner.cs`; register listeners with `AddListener` |
| Analyze a sample file | `FileAnalysisTestsRunner`, with samples in `src/SLCore.IntegrationTests/Resources` |
| Real Roslyn analysis | `AdhocWorkspace`, as in `src/RoslynAnalyzerServer.IntegrationTests/Analysis/RoslynAnalysisServiceIntegrationTests.cs` |
| Real analysis HTTP server | `HttpServerStarter` and `HttpRequester` in `src/RoslynAnalyzerServer.IntegrationTests/Http/Helper` |
| Threading | `NoOpThreadHandler`; `ThreadHelper.SetCurrentThreadAsUIThread` when code asserts the UI thread |
| Logger | `TestLogger`, or `Substitute.ForPartsOf<TestLogger>()` to also verify calls |
| Async initialization | `MockableInitializationProcessor.CreateFactory<T>` |
| MEF import and lifetime | `MefTestHelpers` |
| Environment variables | `EnvironmentVariableScope` |

Unless a path is given, these live in `src/TestInfrastructure`.

Tests use MSTest, FluentAssertions and NSubstitute. Use NSubstitute in new tests, although Moq remains in existing ones.

Test classes run in parallel (`src/TestInfrastructure/TestParallelization.cs`), so do not leave process-wide state changed.

## Fake versus real

Fake what is outside the code under test:

- Visual Studio services and SDK objects.
- The file system (`IFileSystemService`, or `MockFileSystem`), unless the file handling itself is under test.
- In SLCore integration tests, the IDE side that SLCore reads: settings, folders and connections.

Run for real:

- SLCore and the analyzer plugins in SLCore integration tests.
- Roslyn compilation and analysis, and the HTTP server, where their behavior is what the test checks.
- The classes of this repository that are cheap to construct.

For SLCore listeners, register the real one when its behavior is under test and substitute only its IDE-facing dependencies.
Substitute a listener interface only to supply input to SLCore or to capture its output, as `FileAnalysisTestsRunner` does.

`SLCoreTestRunner` runs in standalone mode, without server connections. Connected mode against a real server is covered by the
E2E suite only.

## Avoid

- Substituting a class of this repository when the real one is cheap to use: the test then repeats the implementation.
- Asserting on calls between internal collaborators when a result or an observable effect can be asserted.
- A new E2E test for behavior that an integration or unit test can check.
- `dotnet test` for projects under `src`: CI builds them with `msbuild.exe` and runs them with `vstest.console.exe`.

## Run

Build first (see the Commands section of `AGENTS.md`). Then run one class, keeping `test.runsettings` (it runs tests on an STA
thread):

```sh
vstest.console.exe --Settings:test.runsettings "src/Infrastructure.VS.UnitTests/bin/**/SonarLint.VisualStudio.Infrastructure.VS.UnitTests.dll" --TestCaseFilter:"FullyQualifiedName~ErrorListHelperTests"
```

- SLCore integration tests need SLCore and the analyzer jars downloaded by `build/DownloadDependencies` into their default
  folders under `%LOCALAPPDATA%`. The C++ analysis tests also need the `MSVC` environment variable set to the path of `cl.exe`.
- Package tests read the VSIX that the solution build copies to `binaries/`.
- A new test project must import `src/SonarLint.Test.props` and have an assembly name matching `Sonar*.*Tests.dll`, or CI does
  not run it.
