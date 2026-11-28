# GitHub updates

Open **Ajustes → Instalación y actualizaciones** to check immediately, review release notes, download and validate the latest stable package, then choose **Actualizar y reiniciar**. The existing maintenance helper preserves data and the previous application version. Recovery stays available from the same page.

Daily checking is enabled by default for managed installations and can be disabled on this page. Checks wait thirty seconds after startup, use a thirty-second deadline and never overlap. Both successful and failed checks are throttled across restarts. Downloads only start on request and have a ten-minute deadline. Visual fixtures do not perform background release checks.

Starting with 0.17.6, metadata and packages are downloaded anonymously over HTTPS from the public repository. No GitHub account, token, GitHub CLI installation or login is required. The updater does not inspect PATH, discover credentials or start external tools. GitHub rate limits and unavailable releases produce clear errors without treating them as a successful check.

Only non-draft, non-prerelease versions newer than the installed three-part version are offered. The package must have the exact versioned Windows x64 ZIP name, a numeric GitHub asset identifier, a bounded size and the SHA-256 digest supplied by GitHub. Download URLs are derived from the fixed repository and identifier rather than followed from release notes. The download digest, archive version, safe paths and every package manifest hash are verified before the existing update review is shown. Interrupted or invalid downloads are removed from their unique temporary directory. A prepared download can be reused during the current session.

GitHub account/repository control is the update trust boundary. These packages have no commercial Windows signature; SHA-256 does not defend against a compromised maintainer account. The updater never silently replaces the running application, offers a downgrade, or installs arbitrary links from release notes.

## Release provenance

For releases carrying GitHub artifact attestations, verify both downloaded assets against the repository and release workflow:

```powershell
gh attestation verify .\Brisa-X.Y.Z-win-x64.zip --repo danieljcorreac/brisa-dock --signer-workflow danieljcorreac/brisa-dock/.github/workflows/release.yml
gh attestation verify .\Brisa-Setup-X.Y.Z-win-x64.exe --repo danieljcorreac/brisa-dock --signer-workflow danieljcorreac/brisa-dock/.github/workflows/release.yml
```

Replace `X.Y.Z` with the release version. A missing attestation does not establish provenance. This optional verification does not change the in-app updater or replace Windows publisher signing.

Metadata and download behavior follow the [GitHub release asset API](https://docs.github.com/en/rest/releases/assets).
