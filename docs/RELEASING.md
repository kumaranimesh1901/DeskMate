# Publish a new version

1. Add `release-notes/<version>.md`, for example `release-notes/1.0.1.md`, and describe what changed.
2. On GitHub open **Actions › Release › Run workflow**.
3. Type the version, for example `1.0.1`, and click **Run workflow**.

GitHub then tests and builds the Mac app and the Windows app, makes the disk image and the two Windows installers, installs and opens each as a check, and publishes them together with their checksums. If a step fails, nothing is published. The website shows the new version on its own, usually within minutes.

Tick *Test release* to publish a version that the website does not show.

Both apps always get the same version number, in one release, so that *latest* is right for everyone.

## Once: the key for Windows updates

The Windows app installs an update only when it is signed with DeskMate's own key. The app contains the public half. The private half exists only as a GitHub secret.

1. On a Mac, open Terminal and run these two lines:

   ```
   openssl ecparam -name prime256v1 -genkey -noout -out ~/Desktop/deskmate-update-key.pem
   openssl ec -in ~/Desktop/deskmate-update-key.pem -pubout | tee /dev/tty | pbcopy
   ```

2. The second line prints a text from `BEGIN PUBLIC KEY` to `END PUBLIC KEY` and copies it. Save it as `shared/update-key.pem` in this repository. This half may be public.
3. Open `deskmate-update-key.pem` on the desktop with TextEdit and copy everything. On GitHub open **Settings › Secrets and variables › Actions › New repository secret**, name it `UPDATE_SIGNING_KEY` and paste.
4. Keep the file somewhere safe, such as a password manager, and delete it from the desktop. Never send it to anybody and never put it into the repository.

Without the key everything else works, but the app only tells people about a new version and opens the website. Whoever has the private key can sign updates that every copy accepts. If it leaks, make a new one, put both public halves into `shared/update-key.pem` for one release, and only the new one into the next.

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

## Optional: signing the Windows installer

Without a certificate, Windows SmartScreen warns people on the first start, and the website says so. The choices, from [Microsoft's overview](https://learn.microsoft.com/windows/apps/package-and-deploy/code-signing-options) in December 2026:

| Choice | Cost | Warning |
|---|---|---|
| Microsoft Store, as an MSIX package | Free | None. Needs a separate package and Microsoft's review |
| Azure Artifact Signing | About $10 a month | Stays until enough people have installed DeskMate. Individuals only from the USA and Canada |
| Certificate from an authority such as DigiCert or Sectigo | $150 to $300 a year | Stays until enough people have installed DeskMate |

If you get a certificate as a .pfx file, add `WINDOWS_CERTIFICATE` (the file as Base64) and `WINDOWS_CERTIFICATE_PASSWORD`. This part has not been run yet, because no certificate was available.

## Other chips

Releases are for Apple Silicon. To add Intel, change `ARCHS` in the workflows, `--arch` in `app/Scripts/build-app.sh` and the check in `app/Scripts/package.sh`. The website reads the architectures from the release.
