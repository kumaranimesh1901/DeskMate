# Publish a new version

1. Add `release-notes/<version>.md`, for example `release-notes/1.0.1.md`, and describe what changed.
2. On GitHub open **Actions › Release › Run workflow**.
3. Type the version, for example `1.0.1`, and click **Run workflow**.

GitHub then tests the app, builds it on a Mac, makes the disk image, installs and opens it as a check, and publishes it with its checksum. If a step fails, nothing is published. The website shows the new version on its own, usually within minutes.

Tick *Test release* to publish a version that the website does not show.

## From test release to everyone

1. Open the version under **Releases** and click **Edit**.
2. Under **Release label** choose **Latest**, then click **Update release**.

Visitors' browsers show the new version within about 10 minutes. The page itself still names the old version until the website is rebuilt: in Cloudflare open the Pages project, then **Deployments**, and retry the newest one.

## Optional: rebuild the website after each release

Visitors' browsers already ask GitHub for the newest version. Rebuilding also updates the text that search engines read.

1. In Cloudflare open the Pages project, then **Settings › Builds › Deploy hooks**, and add one for `main`.
2. On GitHub open **Settings › Secrets and variables › Actions** and save the address as `CLOUDFLARE_DEPLOY_HOOK`.

## Optional: signing and notarising

Without these secrets the app is signed ad hoc, and people must allow it once under *Privacy & Security › Open Anyway*. The website says so. With an [Apple Developer Program](https://developer.apple.com/programs/) membership, add these under **Settings › Secrets and variables › Actions**:

| Secret | What it is |
|---|---|
| `MACOS_CERTIFICATE_P12` | Your *Developer ID Application* certificate and key, exported from Keychain Access as .p12, then `base64 -i cert.p12` |
| `MACOS_CERTIFICATE_PASSWORD` | The password chosen for that export |
| `APPLE_ID` | The Apple Account of the membership |
| `APPLE_TEAM_ID` | The team ID from the membership page |
| `APPLE_APP_PASSWORD` | An app-specific password from account.apple.com |

Never put these in a file in the repository. A release is only marked as notarised after `stapler validate` finds Apple's ticket in the file. This part of the workflow has not been run yet, because no membership was available.

## Other chips

Releases are for Apple Silicon. To add Intel, change `ARCHS` in the workflows, `--arch` in `app/Scripts/build-app.sh` and the check in `app/Scripts/package.sh`. The website reads the architectures from the release.
