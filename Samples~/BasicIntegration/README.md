# Basic Integration

Two scenes with the same UI. Both send `LevelFailed`, `PurchaseUIShown` and `PurchaseCompleted` and show the latest `EventResult`.

| Scene | How it sends |
| --- | --- |
| `Scenes/InspectorDemo` | A `MersoEventEmitter` on each button. `onClick` calls `SendEvent()`. `onResult` calls `ResultPanel.Show`. There is no telemetry code. |
| `Scenes/CodeApiDemo` | `CodeApiExample` calls `MersoTelemetry.Behavioral` and `MersoTelemetry.Transactional`. |

Both include a `MersoSessionTracker`. Events show up in **Window > Merso > Event Debugger** as soon as they are queued.

When you press a button, the **Last Result** panel switches to `Sending` with animated dots and the button pulses. The state stays until the final result arrives (`Accepted`, `Duplicate` or `Failed`). With several events in flight, the panel shows how many are still waiting. The SDK groups sends into batches, so the response can take up to `flushIntervalSec` (10 s by default).

The header chip is a dropdown with the four sample scenes: `INSPECTOR` and `CODE API` (this sample) and `PLAYGROUND` and `CUSTOM` (the **Event Playground** sample). Open it and pick one to change scene. All four are always listed; if one is missing, the console names it and you stay on the current scene.

For the switch to work, import both samples and add `InspectorDemo`, `CodeApiDemo`, `EventPlayground` and `CustomEventPlayground` to **File > Build Settings**.

## Configuration

`Resources/MersoTelemetryConfig.asset` points at Dev and ships with no API key. Without a key, events stay `Queued` (or move to `Failed` when a send is attempted) and the debugger still shows them.

To see `Accepted`, paste the Dev environment API key into that asset. Do not commit the key.

That `Resources` folder is included in the build of the project that imports the sample. Before you ship the game, replace the asset with your project's or delete the sample's so the demo config is not packaged.

## TextMeshPro (required)

The UI uses TextMesh Pro with the `Inter SDF` font from `Shared/Fonts` (OFL license, see `OFL.txt`). The shader that draws it (`TextMeshPro/Mobile/Distance Field`) comes with the **TMP Essential Resources**, so import them before you open the scenes:

**Window → TextMeshPro → Import TMP Essential Resources**, then press **Import**.

Without them the text renders pink or not at all, and the console shows `Inter SDF Material doesn't have _Stencil property`. When the samples are imported and the resources are missing, the SDK asks you to import them. **Tools → Merso → Check TMP Essentials** runs the same check at any time.
