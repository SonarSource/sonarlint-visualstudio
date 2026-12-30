# sonarlint-visualstudio

SonarQube extension for Visual Studio providing code quality and security feedback directly in the IDE

This file is an index, not a manual: keep it under 150 lines and read only the docs the task needs.

## This repository is public

Anyone can read it, including its git history. That covers code, comments, docs, test data, commit messages and pull requests.
Never write any of the following here, even when asked to, or when it is the reason for a change:

- Security: undisclosed vulnerabilities, how to exploit them, or what a security fix protects against. Commit such a fix as `Fix <ticket ID>`.
- Credentials: their values, where they are stored, who can use them, how they are rotated.
- Infrastructure: internal hostnames, IP addresses, URLs and accounts, and the limits or gaps of internal systems.
- Business: customer names or data, incidents, contracts, unannounced plans.
- People: names, contact details, on-call rotations, internal chat channels.

When a decision rests on such information, record the rule and only the reasoning that can be public; cite the ticket ID for the rest.
Then tell the user what you left out and suggest an internal home for it, such as Confluence.
Information that is already public, such as documented product features or how to report a vulnerability, is fine.

## Scope

SonarQube for Visual Studio, the extension for Visual Studio 2022 and 2026: product and test code in `src/`, build and packaging
in `build/`, E2E tests in `tests/e2e/`. This repository does not contain the source code of the analyzers or of the SLCore
backend (SonarSource/sonarlint-core). The build downloads their binaries, using the versions pinned in
`src/EmbeddedSonarAnalyzer.props`.

The Roslyn plugin of `SonarSource/sonarqube-ide-visualstudio-roslyn` requests and cancels analyses through the HTTP server in
`src/RoslynAnalyzerServer`: both repositories must agree on that protocol.

## Commands

Windows only, with Visual Studio's `msbuild.exe` and `vstest.console.exe` on the `PATH`. Package restore reads the variables
named in `nuget.config`. Code analysis runs in CI; there is no local lint command.

```sh
msbuild.exe build/DownloadDependencies -p:VsVersion=17.0 -p:VsTargetVersion=2022
dotnet restore SonarQube.VisualStudio.sln --locked-mode
msbuild.exe SonarQube.VisualStudio.sln -p:VsVersion=17.0 -p:VsTargetVersion=2022 -p:SignArtifacts=false -p:DeployExtension=false -p:Configuration=Release
# Full suite, as CI runs it; to run a single class, see docs/testing.md
vstest.console.exe --Settings:test.runsettings "src/**/bin/**/Sonar*.*Tests.dll"
```

## Tests

Read `docs/testing.md` before writing or changing tests.

## Documentation

`docs/` describes the repository as it is now. Read `docs/documentation-conventions.md` before editing it.
Update the affected doc in the same change as the code. Start from `docs/index.md`.
Read `docs/coding_style.md` before changing C# code.
