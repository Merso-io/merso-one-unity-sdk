# Event Playground

Two scenes for trying events with whatever data you want:

| Scene                          | What it is for                                               |
| ------------------------------ | ------------------------------------------------------------ |
| `Scenes/EventPlayground`       | Catalog events. The form is built from the catalog fields.   |
| `Scenes/CustomEventPlayground` | Free-form events. You set the name, the type and the fields. |

The header chip switches between these two scenes and the **Basic Integration** ones. For that to work, import both samples and add `InspectorDemo`, `CodeApiDemo`, `EventPlayground` and `CustomEventPlayground` to **File > Build Settings**. If one is missing, the console names it and you stay on the current scene.

## EventPlayground (catalog)

Pick the type first (`Session`, `Behavioral`, `Progression` or `Transactional`), then an event of that type, fill its fields and press **Send**. It opens on `Behavioral` / `LevelFailed`. The **Payload** panel shows the JSON that will be sent. **Last Result** switches to `Sending` and, when the server answers, shows `Delivery`, `Mapping`, flags and validation errors.

Fields marked `*` are required. An optional field is included in the payload only when you check **Include**. Numbers use a decimal point (`1.5`).

Right after sending, the scene calls `MersoTelemetry.Flush()` so it does not wait for the 10 s batch. That is only for this demo.

## CustomEventPlayground (free-form events)

Type the event name, pick the type (`Session`, `Behavioral`, `Progression` or `Transactional`) and add fields with **+ Add field**. Each field has a name, a type (`Text`, `Int`, `Float` or `Bool`) and a value. An empty row is ignored. Numbers use a decimal point.

- **Payload** shows the JSON live. **Copy JSON** copies it to the clipboard.
- **Local checks** runs `TrackValidation.Check` before sending and shows the flags the server would set (`non_pascal_event_name`, `non_snake_case_keys`). They only warn: sending is not blocked.
- **Send** is blocked if the name is missing, a field is incomplete or names are duplicated.

A free-form event is not in the catalog, so the normal result is `Accepted` + `Unmapped`. The event reaches the real project of the active environment (the `DEV` chip), so use test names.

## Configuration

`Resources/MersoTelemetryConfig.asset` points at Dev and ships with no API key. Paste the Dev environment key into that asset to see `Accepted`. Do not commit the key.

If you also import the **Basic Integration** sample, both ship a `Resources/MersoTelemetryConfig`. Unity loads one of them and does not say which. Keep only one before you try it.

That `Resources` folder is included in the build of the project that imports the sample. Before you ship the game, replace the asset with your project's or delete the sample's.

## TextMeshPro (required)

The UI uses TextMesh Pro with the `Inter SDF` font from `Shared/Fonts` (OFL license, see `OFL.txt`). The shader that draws it (`TextMeshPro/Mobile/Distance Field`) comes with the **TMP Essential Resources**, so import them before you open the scenes:

**Window → TextMeshPro → Import TMP Essential Resources**, then press **Import**.

Without them the text renders pink or not at all, and the console shows `Inter SDF Material doesn't have _Stencil property`. When the samples are imported and the resources are missing, the SDK asks you to import them. **Tools → Merso → Check TMP Essentials** runs the same check at any time.
