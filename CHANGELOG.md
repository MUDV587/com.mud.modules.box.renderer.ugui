# Changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.1] - 2026-12-25

### Fixed

- Resolves the canvas from `root`'s parent hierarchy when `targetCanvas` is left empty.
- `OnEnable` and `LateUpdate` deactivate the root while hidden or unsupported.
- `NineSlice` applies only to `Solid`; dashed and dotted outlines use the procedural shader.
- Demo scripts track and display `Last: none / confirmed / cleared` in the stats bar; refreshed README and preview screenshot.

## [0.1.0] - 2026-12-23

### Added

- Initial package: `UGUIBoxRenderer` with a fill `Image`, procedural outline `Image` and optional 9-slice sprite.
