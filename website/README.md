# DeskMate website

```sh
npm run build    # writes dist/
npm test         # checks dist/ and the release logic
npm run dev      # builds, then shows it at http://localhost:8788
```

There is nothing to install. The sprite sheets come from `../app/Resources` during the build.

## Hosting on Cloudflare Pages

| Setting | Value |
|---|---|
| Production branch | `main` |
| Root directory | `website` |
| Build command | `npm run build` |
| Build output directory | `dist` |

If the dashboard only offers Workers, choose **Create application › From Git repository** instead. The settings are the same, except that there is no output directory. The deploy command stays `npx wrangler deploy`, which reads `wrangler.jsonc`.

Every change on `main` is published automatically. For a custom domain, add it in the Pages project and set the environment variable `SITE_URL`, for example `https://example.com`.

## How downloads stay current

No version number or installer address is written in this folder. The build asks GitHub for the releases of the repository in `site.config.json`, and each visitor's browser asks again. Drafts, test releases and releases without a `.dmg` are ignored. Size, date, download count and checksum come from GitHub. The minimum macOS version, architectures and notarisation come from a hidden line that the release workflow writes into the release notes.

Visitors without a Mac see no download button. The website itself does not use any AI service.
