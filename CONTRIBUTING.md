# Contributing to WART

Thank you for your interest in contributing! Bug reports, documentation improvements and pull requests are welcome.

## Reporting issues

- Search the [existing issues](https://github.com/engineering87/WART/issues) first.
- Use the issue templates and include the WART and .NET versions and a minimal way to reproduce the problem.
- Report security vulnerabilities privately, as described in [SECURITY.md](SECURITY.md).

## Development setup

Requirements: the .NET 10 SDK (the exact version is pinned in `global.json`).

```bash
dotnet build src/WART-WebApiRealTime.sln
dotnet test --solution src/WART-WebApiRealTime.sln
```

With code coverage:

```bash
dotnet test --solution src/WART-WebApiRealTime.sln --coverage --coverage-output-format cobertura --coverage-settings src/WART-Tests/coverage.runsettings
```

Documentation site (DocFX):

```bash
dotnet tool restore
dotnet docfx docs/docfx.json --serve
```

## Pull requests

1. Fork the repository and create a branch from `develop`.
2. Keep changes focused; add or update tests for behaviour changes.
3. Make sure the build has no warnings in `WART-Core` (warnings are errors there) and all tests pass.
4. Update the documentation in `docs/` and the README when you change public behaviour.
5. Open the pull request against `develop`.

The CI runs build and tests on Linux and Windows, code coverage, a vulnerable-package check, API compatibility validation against the previous release, CodeQL and the documentation build.

## Commit messages

Commits follow [Conventional Commits](https://www.conventionalcommits.org/) and are checked by commitlint. Allowed types include `feat`, `fix`, `docs`, `chore`, `ci`, `test`, `refactor`, `perf` and `build`; mark breaking changes with `!` and a `BREAKING CHANGE:` footer.

```text
fix: ignore CancellationToken arguments in request payloads
```

## Releasing (maintainers)

1. Update `<Version>` and `<PackageReleaseNotes>` in `src/WART-Core/WART-Core.csproj`, and move the changes in `CHANGELOG.md` under the new version with the release date.
2. Merge to the release branch and push a tag matching the version: `git tag 8.0.1 && git push origin 8.0.1` (a `v` prefix also works).
3. The `Release` workflow tests, packs, publishes to NuGet and creates the GitHub release.
4. After a new **major** version is published, set `<PackageValidationBaselineVersion>` to it.

## Code of conduct

This project follows a [code of conduct](CODE_OF_CONDUCT.md). By participating, you agree to uphold it.

## License

By contributing, you agree that your contributions are licensed under the [MIT License](LICENSE).
