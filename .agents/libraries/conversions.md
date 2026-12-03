# Conversions notes

`libs/conversions`: `Shiny.DocumentConvert`, `Shiny.ImageConvert` and `Shiny.MovieConvert`, three independent packages
that convert files in-process. Docs: `docs/src/content/docs/conversions/`. Released by the `conversions/vX.Y.Z` tag
(`conversions-release.yml`); untagged builds are `0.0.0-dev`.

## Where the code came from

Copied on 2026-12-02 from ShinyNotch (`~/Desktop/dev/apps/ShinyNotch/src/Shiny.*Convert`), which had copied them from
`shinyorg/conversions` without the Android code. There is no history before the copy. ShinyNotch still has its own
copies; changes here don't flow there (or back) until it references these packages.

## Targets

- Every package: `net11.0`. On a Mac also `net11.0-ios`, `net11.0-maccatalyst` and `net11.0-macos`
  (`Directory.Build.props`), so CI and releases run on macOS. There is no Android target.
- Apple code lives in `Platforms/Apple` and compiles only for the Apple targets (`Directory.Build.targets` adds it,
  because the SDK's default Compile items come after the props files). `APPLE` and `PLATFORM` are defined there.
- `Shiny.MovieConvert`: AVFoundation on Apple, an installed ffmpeg elsewhere (macOS uses both). iOS and Mac Catalyst
  can't start processes, so the csproj leaves the ffmpeg engine files out there; `FfmpegOptions` stays because
  `AddMovieConvert` takes it on every platform.
- `Shiny.DocumentConvert` is pure managed code (Open XML SDK, PdfPig, PeachPDF, AngleSharp).

## Not here yet

- Tests (the originals' test projects weren't copied).
- A skill in `skills/plugins/shiny/skills/`.

## Readmes

Each package packs the `readme.md` in its own project folder (root `Directory.Build.props`). `libs/conversions/README.md`
is the library overview; keep the three package readmes, the docs page and the overview in step.
