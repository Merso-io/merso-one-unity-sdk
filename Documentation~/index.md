# Merso One — documentation

Unity does not import `Documentation~` (the `~` keeps it out of the assets). This is the long-form
documentation for the package. The full user guide is in the
[repository README](https://github.com/Merso-io/merso-one-unity-sdk/blob/main/README.md).

## Contents

1. [Install](#install)
2. [Quick start](#quick-start)
3. [Code API](#code-api)
4. [Components](#components)
5. [`mapping_status` and delivery](#mapping_status-and-delivery)
6. [`player_id` privacy](#player_id-privacy)
7. [Troubleshooting](#troubleshooting)
8. [Catalog and regeneration](#catalog-and-regeneration)

## Install

**Window → Package Manager → `+` → Add package from git URL:**

```
https://github.com/Merso-io/merso-one-unity-sdk.git#v1.0.0
```

Until `v1.0.0` is tagged, use `https://github.com/Merso-io/merso-one-unity-sdk.git` (tracks `main`).

- `#vX.Y.Z` pins the version (always use a published tag when available).
- Dependency `com.unity.nuget.newtonsoft-json`, declared in `package.json`.

## Quick start

1. `Assets → Create → Merso → Telemetry Config`. Save it in a `Resources/` folder as
   `MersoTelemetryConfig`.
2. Set `Active Environment` to `Dev` and paste your `apiKey`. Compiled URLs:
   `Dev` → `https://telemetry.dev.merso.io`, `Prod` → `https://telemetry.merso.io`.
   Use `Base Url Override` only when you need a different one.
3. Call `MersoTelemetry.Initialize();` in `Awake` (optional; otherwise it initializes on the first event).
4. Send with a catalog wrapper or with `Track`.
5. Add a `MersoSessionTracker` to the first scene.

## Code API

Facade `MersoTelemetry` (namespace `Merso.One`):

- `Initialize(config = null)` — starts the SDK; with no argument it loads `Resources/MersoTelemetryConfig`.
- `Track(TelemetryEventType type, string eventName, IDictionary<string, object> payload = null)` —
  generic event; returns the `event_id`.
- `Session.*`, `Behavioral.*`, `Progression.*`, `Transactional.*` — 30 typed catalog wrappers;
  they validate required fields and return the `event_id`.
- `Flush()` — sends what is queued immediately.
- `SetPlayerId(string)` — sets your `player_id`.
- `PlayerId`, `SessionId`, `IsInitialized`, `Config`, `PendingTracks` — state.
- `OnEventResult` — per-event result from the server.
- `SimulateOffline` — keeps and persists events without sending them (diagnostics).

## Components

Under **Add Component → Merso**: `Session Tracker`, `Event Emitter`, `Event Trigger`, `Telemetry Events`.
**Window → Merso → Event Debugger** shows sends in real time.

## Samples

Two samples, imported from **Package Manager → Merso One → Samples**:

- **Basic Integration**: `InspectorDemo` (components wired in the Inspector) and `CodeApiDemo` (typed API).
- **Event Playground**: `EventPlayground` (catalog events) and `CustomEventPlayground` (free-form events).

Both need the **TMP Essential Resources** (**Window → TextMeshPro → Import TMP Essential Resources**).
Without them the text renders pink or not at all, and the console shows
`Inter SDF Material doesn't have _Stencil property`. When the samples are imported and the resources are
missing, the Editor prompts you to import them. **Tools → Merso → Check TMP Essentials** runs the check again.

## `mapping_status` and delivery

- `mapping_status` (server): `mapped`, `unmapped`, `invalid` (with `validation_errors`).
- `DeliveryStatus` (SDK): `Queued`, `Sending`, `Accepted`, `Duplicate`, `Retrying`, `Failed`.
- They are independent: an `Accepted` event can still come back `unmapped` or `invalid`.

## `player_id` privacy

Anonymous GUID per install, stored in `PlayerPrefs` (`merso.player_id`). With `SetPlayerId`, do not use PII;
an email is warned about and the server flags it `pii_suspected`. `session_id` is new on every launch.

## Troubleshooting

- HTTP blocked → **Project Settings → Player → Allow downloads over HTTP** while you use `http://`.
- `401` missing or wrong key (sending pauses); `403` the key is not allowed for that project;
  `invalid` check `validation_errors`; `unmapped` a name or field is outside the catalog.

## Catalog and regeneration

The catalog lives in `Editor/Codegen/catalog.json`. After you replace that file, run
**Tools → Merso → Regenerate Events** and bump a `MINOR` version. The active `catalog_version`
is in `CatalogInfo.CatalogVersion`.
