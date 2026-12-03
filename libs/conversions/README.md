# Shiny Conversions

Three independent libraries that convert files in-process, with no external services:

| Package | Converts |
|---|---|
| [Shiny.DocumentConvert](src/Shiny.DocumentConvert/readme.md) | Word, Excel, CSV, HTML, PDF, Markdown and plain text, plus document properties. Pure managed code. |
| [Shiny.ImageConvert](src/Shiny.ImageConvert/readme.md) | JPEG, PNG, WebP, GIF, BMP, ICO, HEIC and AVIF, resizing and compression quality, plus EXIF metadata. |
| [Shiny.MovieConvert](src/Shiny.MovieConvert/readme.md) | MP4, MOV, M4V, MKV, AVI and WebM transcoding (AVFoundation on Apple, an installed ffmpeg elsewhere), plus metadata. |

Every package targets `net11.0`; on a Mac they also build for iOS, Mac Catalyst and macOS, where HEIC/AVIF images and
movie transcoding use the platform's own codecs. Each package registers with one call (`AddDocumentConvert()`,
`AddImageConvert()`, `AddMovieConvert()`) and its readme shows the API.
