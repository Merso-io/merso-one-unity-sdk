# Changelog

All notable changes to `com.merso.one` are recorded here.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
and the package uses [Semantic Versioning](https://semver.org/):
`MAJOR` if it breaks the public API, `MINOR` for new events or features, `PATCH` for fixes.

## [Unreleased]

### Added

- **TMP Essentials check**: when the samples are imported and the TextMeshPro Essential Resources are
  missing, the Editor asks to import them. **Tools → Merso → Check TMP Essentials** runs the check on demand.

### Fixed

- Samples: the TextMeshPro Essential Resources are required, not optional. Without them the Inter SDF
  material loses its shader and the console logs `Material doesn't have _Stencil property`.

## [1.0.0] - 2026-11-27

First stable release. Installable with `Add package from git URL` using the tag `v1.0.0`
(tag pending platform QA).

### Added

- **Telemetry core** (`MersoTelemetry`): `Initialize`, `Track`, `Flush`, `SetPlayerId`,
  identity (`PlayerId`/`SessionId`) and the `OnEventResult` event.
- **Configuration** `MersoTelemetryConfig` (ScriptableObject): environments, API key, batch size,
  flush interval, timeout, strict validation and log level.
- **Transport** `UnityWebRequest` with retries and response classification (`mapped`,
  `unmapped`, `invalid`; `401`/`403` pause sending).
- **Queue** with batching, flush on an interval and **offline persistence** (resend on reconnect).
- **Catalog of 30 events** with typed wrappers (`Session`, `Behavioral`, `Progression`,
  `Transactional`), generated enums and client-side required-field validation. Generator:
  **Tools → Merso → Regenerate Events**.
- **No-code components**: `MersoSessionTracker`, `MersoEventEmitter` (inspector adapted to the
  selected event), `MersoEventTrigger` and `MersoTelemetryEvents`.
- **Event Debugger** (**Window → Merso → Event Debugger**): a real-time table with delivery,
  `mapping_status`, the JSON envelope and the server response; filters, *Flush now*, *Clear* and
  *Simulate offline*.
- **Documentation**: repository README, `Documentation~` and the compatibility table
  SDK ↔ `catalog_version` ↔ engine.

### Compatibility

- Unity 2022.3.62f2 or newer.
- `catalog_version`: `sha256:ab2379d8e91626a1a935e1e0b29e7bf5d9a1a598b96464ead998b4a7b97b8c87`.
- Requires an engine that uses one API key per project.
- Compiled hosts: Dev `https://telemetry.dev.merso.io`, Prod `https://telemetry.merso.io`.

[Unreleased]: https://github.com/Merso-io/merso-one-unity-sdk/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/Merso-io/merso-one-unity-sdk/releases/tag/v1.0.0
