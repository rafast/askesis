# Changelog

## [0.6.0](https://github.com/rafast/askesis/compare/v0.5.0...v0.6.0) (2026-12-31)


### Features

* **ios:** add the app icon ([#47](https://github.com/rafast/askesis/issues/47)) ([3f3af08](https://github.com/rafast/askesis/commit/3f3af08af8052f4f7195bda43979a22ee8ea44da))
* **ios:** draw the growth rings on the sign-in screen ([#46](https://github.com/rafast/askesis/issues/46)) ([1e6b087](https://github.com/rafast/askesis/commit/1e6b087d0539a7d819f269c14e6e478173b50a3b))
* **ios:** keep the user signed in ([#38](https://github.com/rafast/askesis/issues/38)) ([8f5c3dd](https://github.com/rafast/askesis/commit/8f5c3dd5ef4a8362cbc5b91201d3472b3d9a7872))
* **ios:** renew the access token ([#42](https://github.com/rafast/askesis/issues/42)) ([243fa21](https://github.com/rafast/askesis/commit/243fa21455b124dc3850a0e6ca1388c03245af94))
* **ios:** show who is signed in and why access fails ([#43](https://github.com/rafast/askesis/issues/43)) ([1a32ad6](https://github.com/rafast/askesis/commit/1a32ad635de79373a4d7268d6856ebcb15255306))
* **ios:** use the Askesis colors and components ([#44](https://github.com/rafast/askesis/issues/44)) ([76050cc](https://github.com/rafast/askesis/commit/76050ccd025e7ebbf02faf82ee4dce2060d665ab))

## [0.5.0](https://github.com/rafast/askesis/compare/v0.4.0...v0.5.0) (2026-12-26)


### Features

* **ios:** create the app with its home screen ([#30](https://github.com/rafast/askesis/issues/30)) ([aa62eca](https://github.com/rafast/askesis/commit/aa62eca93849c5df5067841ca8f5097b6c006957))
* **ios:** generate the API client from the contract ([#35](https://github.com/rafast/askesis/issues/35)) ([d5ee313](https://github.com/rafast/askesis/commit/d5ee313d9995ed287ace2858928b7b3ebbf26c77))
* **ios:** sign in with Pocket ID ([#37](https://github.com/rafast/askesis/issues/37)) ([545ae63](https://github.com/rafast/askesis/commit/545ae6391a205b0e415d00f1a2139d6eee5e341e))

## [0.4.0](https://github.com/rafast/askesis/compare/v0.3.0...v0.4.0) (2026-12-25)


### ⚠ BREAKING CHANGES

* **api:** allow only the configured user ([#28](https://github.com/rafast/askesis/issues/28))

### Features

* **api:** allow only the configured user ([#28](https://github.com/rafast/askesis/issues/28)) ([d7acc30](https://github.com/rafast/askesis/commit/d7acc30aabfdc4a159f4a980bc302dd12c303e8e))

## [0.3.0](https://github.com/rafast/askesis/compare/v0.2.0...v0.3.0) (2026-12-25)


### ⚠ BREAKING CHANGES

* **api:** validate Pocket ID tokens instead of Cloudflare Access ([#25](https://github.com/rafast/askesis/issues/25))

### Features

* **api:** validate Pocket ID tokens instead of Cloudflare Access ([#25](https://github.com/rafast/askesis/issues/25)) ([95f6981](https://github.com/rafast/askesis/commit/95f6981b17442de148bf0c184ae3a1c97301425c))

## [0.2.0](https://github.com/rafast/askesis/compare/v0.1.0...v0.2.0) (2026-12-24)


### Features

* **api:** store the daily check-in in PostgreSQL ([#9](https://github.com/rafast/askesis/issues/9)) ([45bff27](https://github.com/rafast/askesis/commit/45bff27a3e321d7113257440baa76ce3add7ad7f))
* **api:** validate the Cloudflare Access token ([#12](https://github.com/rafast/askesis/issues/12)) ([4081bd6](https://github.com/rafast/askesis/commit/4081bd6fdbcb774230333023aba47b0e371c30d0))
* **infra:** run PostgreSQL and the migrations in Kubernetes ([#20](https://github.com/rafast/askesis/issues/20)) ([76d47dc](https://github.com/rafast/askesis/commit/76d47dc641ab7fc42f10bafc1d4f73b0c86d2af0))
* **ingestion:** read wearable data from Garmin ([#16](https://github.com/rafast/askesis/issues/16)) ([a62ae59](https://github.com/rafast/askesis/commit/a62ae5931108fac86d1db680569964a6fba58522))
* **ingestion:** store and read wearable data ([#15](https://github.com/rafast/askesis/issues/15)) ([6eb73f0](https://github.com/rafast/askesis/commit/6eb73f0a12e011e432df8e1bdf274c5644536d29))


### Bug Fixes

* **ci:** sign the published image by its registry address ([#19](https://github.com/rafast/askesis/issues/19)) ([18049fd](https://github.com/rafast/askesis/commit/18049fd67b5fc023d7fd9f772f1b9125b0ea7b87))
