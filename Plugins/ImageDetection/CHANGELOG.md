# Changelog

## [1.5.0](https://github.com/bwmp/Multishock.Plugins/compare/ImageDetection-v1.4.0...ImageDetection-v1.5.0) (2026-12-15)


### Features

* add integrations and update plugin interfaces ([1616b8a](https://github.com/bwmp/Multishock.Plugins/commit/1616b8abacc70696e346391ad96f93839e9aaba9))
* add WebSocket Control plugin for local command server ([a8bac9b](https://github.com/bwmp/Multishock.Plugins/commit/a8bac9bcdf0df913fb487d7fe8335260be9b1bd8))
* Implement auto message feature for Twitch integration ([bc3fc9f](https://github.com/bwmp/Multishock.Plugins/commit/bc3fc9ffe62926807ca41fa4d37df32dc8575a0b))
* **plugins:** improve cross-platform builds and plugin lifecycle ([4589d0e](https://github.com/bwmp/Multishock.Plugins/commit/4589d0e079ef9cda20bfc2795cb04b86921156b7))
* update plugin versions and SDK across multiple plugins ([58fdb70](https://github.com/bwmp/Multishock.Plugins/commit/58fdb705d10a492241b654a9261b44158d5a1673))


### Bug Fixes

* **image-detection:** locate libcvextern in platform-specific Linux build directories ([764a6fd](https://github.com/bwmp/Multishock.Plugins/commit/764a6fdfd64bd86b0894523a3c0db4c86f457377))


### Code Refactoring

* restructure project to use shared build settings and improve plugin packaging ([8d95b32](https://github.com/bwmp/Multishock.Plugins/commit/8d95b328fbc153eb15e78cafc2a2420b5ce24f16))

## [1.4.0](https://github.com/bwmp/Multishock.Plugins/compare/ImageDetection-v1.3.0...ImageDetection-v1.4.0) (2026-07-26)


### Features

* update plugin version to 1.3.0 and adjust build metadata ([608a879](https://github.com/bwmp/Multishock.Plugins/commit/608a8797b135494a4f2c3cc3e885f63cc8e6a702))

## [1.3.0](https://github.com/bwmp/Multishock.Plugins/compare/ImageDetection-v1.2.0...ImageDetection-v1.3.0) (2026-07-13)


### Features

* **RandomNodes:** Add utility nodes for random choices, numbers, text checks, and current time ([9999d23](https://github.com/bwmp/Multishock.Plugins/commit/9999d233a1e7bd372c6a929e7a3d40555633f7e2))

## [1.2.0](https://github.com/bwmp/Multishock.Plugins/compare/ImageDetection-v1.1.0...ImageDetection-v1.2.0) (2026-03-24)


### Features

* **ImageDetection:** add legacy module importing ([360f960](https://github.com/bwmp/Multishock.Plugins/commit/360f960e25671b62f5cd5bb04dece3262cc3c6bc))
* **ImageDetection:** Add OCR detection mode for text detection ([360f960](https://github.com/bwmp/Multishock.Plugins/commit/360f960e25671b62f5cd5bb04dece3262cc3c6bc))
* **ImageDetection:** update to be a lot more platform agnostic (wip) ([49c0209](https://github.com/bwmp/Multishock.Plugins/commit/49c020965021cebef19aaef93e2260291f2e8ba1))
* Implement global hotkey service for region picker functionality ([68751be](https://github.com/bwmp/Multishock.Plugins/commit/68751bed37c5a6aa0a189df6adc81accd12e9554))


### Code Refactoring

* **ImageDetection:** remove unused native library loader and related files; update project to copy dependencies for .msplugin packaging ([b2d2aac](https://github.com/bwmp/Multishock.Plugins/commit/b2d2aac30b1821af18e4bb00fc987b7f1b9b2eb8))

## [1.1.0](https://github.com/bwmp/Multishock.Plugins/compare/ImageDetection-v1.0.0...ImageDetection-v1.1.0) (2026-02-01)


### Features

* **ImageDetection:** honestly too much to list but similar feature match to existing implementation in v3 ([93c193e](https://github.com/bwmp/Multishock.Plugins/commit/93c193eb17d8b1e18df09afb08ca3dd4bb6da0c4))
* **ImageDetection:** implement toasts for detection triggers ([563f0c2](https://github.com/bwmp/Multishock.Plugins/commit/563f0c2908bc04b36672fc0fce09d85889fdd54c))


### Bug Fixes

* **ImageDetection:** Detection trigger dialog being MASSIVE ([563f0c2](https://github.com/bwmp/Multishock.Plugins/commit/563f0c2908bc04b36672fc0fce09d85889fdd54c))

## [1.0.0] - 2026-01-11

### Features

- Initial release of Image Detection plugin
