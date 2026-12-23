# Publishing a release

Installed copies update from the releases of this repository
(`RepositoryUrl` in `Shared/ProductVersion.cs`).

1. On GitHub, open **Actions → Release → Run workflow**.
2. Leave the version empty to use the next number, or enter a higher one.

The workflow runs the tests, builds the MSI and portable ZIP for x64 and ARM64,
installs the x64 MSI once as a check, and publishes the release. Nothing is
published if a step fails. The version is stamped during the build, so there is
no version number to edit by hand.

Ordinary pushes never publish a release. A push that changes the packaging
builds the same files and keeps them for 14 days under the workflow run.

The MSI is not code-signed, so Windows may show a SmartScreen warning.
