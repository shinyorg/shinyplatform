# Releasing

Every library releases on its own. A release is one git tag: pushing it builds, tests and packs that library
**only**, pushes its packages to nuget.org and creates its GitHub release. Nothing else in the repo is built or
published, and nothing ever publishes from a push to `main`.

## The tag is the version

There is no version number in the repo to bump. The root `Directory.Build.props` sets `0.0.0-dev` for local and
CI builds; the release workflow reads the version from the tag and passes `-p:Version=<version>` to every build and
pack step.

| Tag | Publishes |
|---|---|
| `<library>/vX.Y.Z` | that library at `X.Y.Z` |
| `<library>/vX.Y.Z-beta.1` | a prerelease: the NuGet packages and the GitHub release are both marked prerelease (anything after `-`) |
| `firebase/vX.Y.Z` | Firebase push line (push + Firebase/Firestore bindings) |
| `firebase/firestore-vX.Y.Z` | Firebase Firestore line (`Shiny.DocumentDb.Firestore.Mobile`); needs a `firebase/v*` tag behind it, so release the push line first if the bindings changed |

`<library>` is the folder name under `libs/`: actors, appdevicebridge, aspire, aspnet, controls, conversions, documentdb, efcore,
extensions, firebase, health, httpserver, hubs, localizegen, mauiplatforms, mauishell, mediator, msbuildpermissions,
music, obd, pushextensions, recogintelligence, shiny, speech.

## How to release

1. Merge everything for the release to `main`. A release workflow refuses any commit that isn't on `main`.
2. Add the release notes to the library's `docs/src/content/docs/<section>/release-notes.mdx` under the version you
   are about to tag.
3. Tag the commit on `main` and push the tag:

   ```bash
   git checkout main && git pull
   git tag mediator/v7.2.0
   git push origin mediator/v7.2.0
   ```

4. Watch `<library>: Release` in the Actions tab. It runs in this order: version check, require main, build, test,
   pack, upload the packages as an artifact, NuGet login (OIDC trusted publishing), `dotnet nuget push`
   (`--skip-duplicate`), GitHub release with generated notes.

If it fails after some packages were pushed, fix the cause and re-run the failed job: `--skip-duplicate` pushes only
what is missing. If the code itself needs fixing, merge the fix and tag the next version. Don't move a tag that
has already pushed packages, because NuGet versions are permanent.

## Releasing more than one library

Libraries consume each other as published NuGet packages, so release the dependency first. For example, for an
httpserver change that documentdb uses:

1. Tag and release `httpserver/vX.Y.Z`, and wait for it to finish and appear on nuget.org.
2. Bump the httpserver pin in the root `Directory.Packages.props` and merge that to `main`.
3. Tag `documentdb/vA.B.C`.

## Dry runs

Running `<library>: Release` by hand from the Actions tab (**Run workflow**, with a version) builds, tests and
packs at that version and uploads the packages as an artifact. The NuGet login, the NuGet push and the GitHub
release run only for a tag, so a manual run never publishes anything.

## Library specifics

- **mauiplatforms** releases from `mauiplatforms-build.yml`, not a `-release.yml`, and has eight release lines, each
  with its own tag prefix, filter and version property (`<X>NextVersion` names its untagged builds). A tag publishes
  only its own line's packages:
  - `mauiplatforms/vX.Y.Z`: the web packages (`Platform.Maui.Web*`, `mauiplatforms.build.slnf`, `NextVersion`). Builds
    of `main` produce preview-labelled artifacts only.
  - `mauiplatforms/tvos-vX.Y.Z`: the tvOS backend (`Platform.Maui.TvOS`, `Platform.Maui.Essentials.TvOS`,
    `mauiplatforms.tvos.build.slnf`, `TvOSNextVersion`). Up to 0.9.4-beta the `v` tags released tvOS with web.
  - `mauiplatforms/skia-vX.Y.Z`, `mauiplatforms/mg-vX.Y.Z`, `mauiplatforms/impeller-vX.Y.Z`: the Skia, Microsoft.Maui.Graphics
    and Impeller backends (`mauiplatforms.skia.build.slnf`, `mauiplatforms.graphics.build.slnf`,
    `mauiplatforms.impeller.build.slnf`; Impeller's natives come from the `shinyorg/impeller-natives` release pinned in
    `libs/mauiplatforms/eng/impeller/impeller.lock.json`).
  - `mauiplatforms/drawn-vX.Y.Z` and `mauiplatforms/themes-vX.Y.Z`: the drawn controls layer (`Platform.Maui.Drawn*`)
    and the themes (`Platform.Maui.Themes*`), built on the backends' newest released tags, so release the backends first.
  - `mauiplatforms/controls-vX.Y.Z`: the library's `Shiny.Maui.Controls.*` packages (`mauiplatforms.controls.build.slnf`),
    built on the newest `v`, `tvos-v`, `skia-v` and `drawn-v` releases, so release those first.

  Its web samples deploy only when `mauiplatforms: Web Samples` is run by hand.
- **documentdb** also publishes the admin Docker image and extension (`documentdb-admin-*.yml`) on a tag, under the
  same version.
- **msbuildpermissions** pushes with the `NUGETAPIKEY` secret; every other library uses NuGet trusted publishing.

## One-time setup (repo admins)

- nuget.org trusted-publishing policy (owner `aritchie`) for every `<library>-release.yml` and
  `mauiplatforms-build.yml` in `shinyorg/shinyplatform`. Without a policy, the NuGet login step fails.
- Secrets: `NUGETAPIKEY` (msbuildpermissions), `DOCKERHUB_USERNAME` / `DOCKERHUB_TOKEN` (documentdb admin images).
- The `xcode-27` larger runner must be available to this repo.

More detail on every workflow: [.agents/ci-and-releases.md](.agents/ci-and-releases.md).
