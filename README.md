# Merso One — Unity SDK

Telemetry SDK for Unity. It sends game events to the Merso telemetry engine with a queue,
retries, offline persistence and a catalog of 30 events with typed wrappers.

- Package: `com.merso.one`
- Minimum supported Unity: **2022.3.62f2**

## Install (git URL)

In Unity: **Window → Package Manager → `+` → Add package from git URL** and paste the URL with the
version tag:

```
https://github.com/Merso-io/merso-one-unity-sdk.git#v1.0.0
```

- `#v1.0.0` pins the version. Always use a published tag; without one you get `main`, which can change.
- Until `v1.0.0` is tagged, install from `main`:
  `https://github.com/Merso-io/merso-one-unity-sdk.git`
- Dependency: `com.unity.nuget.newtonsoft-json` (resolved automatically; declared in `package.json`).

## Quick start (5 steps)

1. **Create the configuration.** `Assets → Create → Merso → Telemetry Config`. Leave the asset in a
   `Resources/` folder named `MersoTelemetryConfig` so the SDK loads it on its own.
2. **Pick the environment and the API key.** On the asset, set `Active Environment` to `Dev` and paste
   your `apiKey` for that environment. The URL is compiled in
   (`Dev` → `https://telemetry.dev.merso.io`, `Prod` → `https://telemetry.merso.io`);
   use `Base Url Override` only when you need a different one.
3. **Initialize** at startup (optional: if you do not call it, the SDK initializes on the first event
   using the `Resources` config):

   ```csharp
   using Merso.One;

   void Awake()
   {
       MersoTelemetry.Initialize(); // loads Resources/MersoTelemetryConfig
   }
   ```

4. **Send an event** with a catalog wrapper (typed) or with `Track` (free-form):

   ```csharp
   // Catalog wrapper (recommended): names and payload are already validated.
   MersoTelemetry.Session.SessionStarted(
       device: SystemInfo.deviceModel,
       platform: Application.platform.ToString(),
       appVersion: Application.version);

   // Generic event, for something that is not in the catalog.
   MersoTelemetry.Track(TelemetryEventType.Behavioral, "TutorialSkipped");
   ```

5. **Add a `MersoSessionTracker`** to a GameObject in the first scene so it opens and closes the
   session (and the heartbeat) without code. To send from the UI, use the
   **Merso → Event Emitter** component and wire `SendEvent()` to a `Button.onClick`.

While `baseUrl` is `http://`, enable **Project Settings → Player → Allow downloads over HTTP**
(see [Troubleshooting](#troubleshooting)).

## Code API

Static facade `MersoTelemetry` (namespace `Merso.One`):

| Member | What it does |
| ------ | ------------ |
| `Initialize(config = null)` | Starts the SDK. With no argument it loads `Resources/MersoTelemetryConfig`. |
| `Track(type, eventName, payload = null)` | Sends a generic event. Returns its `event_id`. |
| `MersoTelemetry.Session.*`, `Behavioral.*`, `Progression.*`, `Transactional.*` | 30 typed catalog wrappers. They return the `event_id`. |
| `Flush()` | Sends what is queued without waiting for the batch or the interval. |
| `SetPlayerId(string)` | Sets your own `player_id` (see [player_id privacy](#player_id-privacy)). |
| `PlayerId`, `SessionId` | Current identity. |
| `OnEventResult` (event) | Per-event result from the server (`event_id`, `mapping_status`, errors). |
| `SimulateOffline` | Diagnostics: keeps and persists events without sending them (see Event Debugger). |
| `IsInitialized`, `Config`, `PendingTracks` | Read-only state. |

Wrappers with required fields validate them on the client. Catalog enums have their own type
(`SessionEndedReason`, and so on) and a `string` overload for free-form values.

## Visual components (no code)

Under **Add Component → Merso**:

- **Session Tracker** — opens and closes the session and sends the heartbeat; recovers a session that ended in a crash.
- **Event Emitter** — pick a catalog event (or `Custom`), fill its fields in the inspector and fire it with `SendEvent()` from a `Button.onClick`. Outputs `onAccepted`, `onFailed`, `onResult`.
- **Event Trigger** — fires the emitter on its own: on `Start`, on collision or on click.
- **Telemetry Events** — exposes the global `OnEventResult` as a `UnityEvent` so a scene can react to it.

**Window → Merso → Event Debugger** shows each event in real time, its delivery, its
`mapping_status`, the JSON envelope and the server response.

## Samples

Import them in **Window → Package Manager → Merso One → Samples**:

- **Basic Integration**: `InspectorDemo` (components wired in the Inspector) and `CodeApiDemo` (typed API).
- **Event Playground**: `EventPlayground` (catalog events) and `CustomEventPlayground` (free-form events).

Before you open them, import the **TMP Essential Resources** with **Window → TextMeshPro → Import TMP Essential Resources**.
The samples use TextMesh Pro with a shader that comes in that package. If they are missing, the Editor prompts you
to import them; **Tools → Merso → Check TMP Essentials** runs the check again.

To switch between scenes from the header chip, add `InspectorDemo`, `CodeApiDemo`, `EventPlayground` and
`CustomEventPlayground` to **File → Build Settings**.

## How to read `mapping_status`

The server answers, per event, with a `mapping_status`:

| Value | Meaning | What to do |
| ----- | ------- | ---------- |
| `mapped` | The event and its payload match the catalog. | Nothing: it is fine. |
| `unmapped` | A name or field that is not in the catalog (for example a `Custom` event). | Add it to the catalog if it should count, or check the name. |
| `invalid` | A required field is missing or a value does not validate; `validation_errors` come with it. | Fix the payload; read them in the Event Debugger. |

**Delivery** (`DeliveryStatus`: `Queued`, `Sending`, `Accepted`, `Duplicate`, `Retrying`, `Failed`)
is local to the SDK; the server decides `mapping_status`. An event can be `Accepted` and still
come back `unmapped` or `invalid`: it was accepted and stored, but it did not map.

## `player_id` privacy

- By default the SDK generates an **anonymous GUID** per install and stores it in `PlayerPrefs`
  (`merso.player_id`). It does not contain personal data.
- If you set your own with `SetPlayerId(...)`, **do not use PII**. If it looks like an email, the SDK warns and the
  server flags `pii_suspected`.
- `session_id` is new on every launch.

## Troubleshooting

- **No events go out / HTTP blocked error.** While `baseUrl` is `http://`, enable
  **Project Settings → Player → Allow downloads over HTTP** (`Always allowed`). With `https://` this is not needed.
- **`401 Unauthorized`.** The API key is missing or wrong on the active environment. The SDK pauses sending
  until it is fixed.
- **`403 Forbidden`.** The key is not allowed for that project or route (one key per project).
- **`invalid` events.** A required field is missing or a value does not validate. Open the Event Debugger,
  select the row and read `validation_errors`.
- **Console: `Inter SDF Material doesn't have _Stencil property`, or sample text renders pink.** The TMP Essential
  Resources are missing. Import them with **Window → TextMeshPro → Import TMP Essential Resources** (see [Samples](#samples)).
- **The event shows up as `unmapped`.** The name or a field is not in the catalog. If it should count,
  update `catalog.json` and regenerate (see below).

## Compatibility

| SDK (`com.merso.one`) | `catalog_version` | Minimum engine |
| --------------------- | ----------------- | -------------- |
| 1.0.0 | `sha256:ab2379d8…b97b8c87` | one that uses one API key per project |

The exact `catalog_version` is in `CatalogInfo.CatalogVersion` (generated from `catalog.json`).
When the catalog changes: update `catalog.json` from the engine, then **Tools → Merso → Regenerate Events**,
then bump the `MINOR` version.

## Versioning

- `MAJOR` if it breaks the public API; `MINOR` for new events or features; `PATCH` for fixes.
- History is in [CHANGELOG.md](CHANGELOG.md).

## More documentation

- Long-form package notes: [`Documentation~/index.md`](Documentation~/index.md).
