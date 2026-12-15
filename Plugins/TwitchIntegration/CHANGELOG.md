# Changelog

## [1.5.0](https://github.com/bwmp/Multishock.Plugins/compare/TwitchIntegration-v1.4.0...TwitchIntegration-v1.5.0) (2026-12-15)


### Features

* add integrations and update plugin interfaces ([1616b8a](https://github.com/bwmp/Multishock.Plugins/commit/1616b8abacc70696e346391ad96f93839e9aaba9))
* Implement auto message feature for Twitch integration ([bc3fc9f](https://github.com/bwmp/Multishock.Plugins/commit/bc3fc9ffe62926807ca41fa4d37df32dc8575a0b))
* **plugins:** improve cross-platform builds and plugin lifecycle ([4589d0e](https://github.com/bwmp/Multishock.Plugins/commit/4589d0e079ef9cda20bfc2795cb04b86921156b7))
* update plugin versions and SDK across multiple plugins ([58fdb70](https://github.com/bwmp/Multishock.Plugins/commit/58fdb705d10a492241b654a9261b44158d5a1673))


### Code Refactoring

* restructure project to use shared build settings and improve plugin packaging ([8d95b32](https://github.com/bwmp/Multishock.Plugins/commit/8d95b328fbc153eb15e78cafc2a2420b5ce24f16))

## [1.4.0](https://github.com/bwmp/Multishock.Plugins/compare/TwitchIntegration-v1.3.0...TwitchIntegration-v1.4.0) (2026-07-26)


### Features

* update plugin versions and SDK to 1.13.0 across multiple plugins; add plugin.json template ([f120202](https://github.com/bwmp/Multishock.Plugins/commit/f120202ffdbce976a071688b3aa642cf6079d773))

## [1.3.0](https://github.com/bwmp/Multishock.Plugins/compare/TwitchIntegration-v1.2.0...TwitchIntegration-v1.3.0) (2026-07-13)


### Features

* Add Warning Vibrate option for various Twitch events ([71fed2c](https://github.com/bwmp/Multishock.Plugins/commit/71fed2c9b5e43a168ed8c7edf954004832a67f7c))

## [1.2.0](https://github.com/bwmp/Multishock.Plugins/compare/TwitchIntegration-v1.1.1...TwitchIntegration-v1.2.0) (2026-03-24)


### Features

* **TwitchIntegration:** add ability to import from old multishock config ([7db5ebf](https://github.com/bwmp/Multishock.Plugins/commit/7db5ebf55949fb394680ee4098d66208d1c76d6e))
* **TwitchIntegration:** add guided setup ([7db5ebf](https://github.com/bwmp/Multishock.Plugins/commit/7db5ebf55949fb394680ee4098d66208d1c76d6e))
* **TwitchIntegration:** add hype train configs ([7db5ebf](https://github.com/bwmp/Multishock.Plugins/commit/7db5ebf55949fb394680ee4098d66208d1c76d6e))


### Bug Fixes

* **TwitchIntegration:** dont hardcode plugin id everywhere ([3618802](https://github.com/bwmp/Multishock.Plugins/commit/361880205460493b13d3ac6e12ceef897ec3f472))

## [1.1.1](https://github.com/bwmp/Multishock.Plugins/compare/TwitchIntegration-v1.1.0...TwitchIntegration-v1.1.1) (2026-01-30)


### Bug Fixes

* **TwitchIntegration:** update logger references to use TwitchIntegrationPlugin instead of TwitchIntegration ([00316c1](https://github.com/bwmp/Multishock.Plugins/commit/00316c1745ea4ad4e951e1a0d3f7a290915c0571))

## [1.1.0](https://github.com/bwmp/Multishock.Plugins/compare/TwitchIntegration-v1.0.0...TwitchIntegration-v1.1.0) (2026-01-30)


### Features

* **OBSIntegration:** add nodes to set scene, filter state, source visibility, start/stop recording, start/stop streaming, trigger a hotkey ([f4cc5e9](https://github.com/bwmp/Multishock.Plugins/commit/f4cc5e9034294bfd5d9186f9c354d53ec7fe5ab7))
* **OBSIntegration:** Add trigger nodes for filter, input, recording, scene, source, stream state changes ([f4cc5e9](https://github.com/bwmp/Multishock.Plugins/commit/f4cc5e9034294bfd5d9186f9c354d53ec7fe5ab7))
* **OBSIntegration:** Initial commit ([f4cc5e9](https://github.com/bwmp/Multishock.Plugins/commit/f4cc5e9034294bfd5d9186f9c354d53ec7fe5ab7))
* **ThroneIntegration:** Implement trigger node for when a gift is received ([f4cc5e9](https://github.com/bwmp/Multishock.Plugins/commit/f4cc5e9034294bfd5d9186f9c354d53ec7fe5ab7))
* **ThroneIntegration:** Initial commit ([f4cc5e9](https://github.com/bwmp/Multishock.Plugins/commit/f4cc5e9034294bfd5d9186f9c354d53ec7fe5ab7))
* **TwitchIntegration:** Add trigger nodes for when a cheer or subscription bracket is activated ([f4cc5e9](https://github.com/bwmp/Multishock.Plugins/commit/f4cc5e9034294bfd5d9186f9c354d53ec7fe5ab7))
* **TwitchIntegration:** Allow creating redeems directly in multishock so they can be toggled/edited by multishock ([f4cc5e9](https://github.com/bwmp/Multishock.Plugins/commit/f4cc5e9034294bfd5d9186f9c354d53ec7fe5ab7))

## [1.1.0](https://github.com/bwmp/Plugins/compare/TwitchIntegration-v1.0.0...TwitchIntegration-v1.1.0) (2026-01-11)


### Features

* Add new MultiShock plugin creation and management scripts ([97d66bb](https://github.com/bwmp/Plugins/commit/97d66bb3295dafbc2bb733928d39a3059df9bfb1))

## [1.0.0] - 2026-01-10

### Features

- Initial release of Twitch Integration plugin
