# Save Rescue

Save Rescue is a Unity Editor package that autosaves scenes, prefabs and assets, and keeps recovery copies of scenes that can't be saved in place. Editor only, nothing is included in builds.

It saves:

- Every open scene with unsaved changes, including additively loaded scenes.
- The prefab open in Prefab Mode, when Unity's own Auto Save toggle is off.
- Changed assets, such as materials, ScriptableObjects and animation clips.
- Changed project settings, such as tags and layers. These aren't saved in Play Mode.

## Requirements

- Unity 6000.0 or later. The EditMode tests pass on 6000.0.85f2, 6000.6.12f1 and 6000.7.1f1.
- `com.unity.ugui` 2.0.0, resolved from the package manifest.

## Installation

Add this line to `Packages/manifest.json`:

```json
"saverescue": "https://github.com/tarragonfly/SaveRescue.git?path=Packages/saverescue#1.0.0"
```

Remove any other autosave script from the project first, otherwise both save.

## Settings

The settings are in **Preferences > Save Rescue**. They're per user, apply to every project on the machine, and are serialized to `SaveRescue/SaveRescueSettings.asset` in Unity's preferences folder. An Editor that's already open reads changes made in another Editor after a restart.

| Setting | Default | Effect |
|---|---|---|
| Autosave | On | Turns every automatic save on or off |
| Minutes Between Saves | 2 | Timer interval, 1 to 60 minutes. The timer only saves while the Editor has focus |
| Save When Switching Programs | On | Saves when the Editor loses focus |
| Save Before Play Mode | On | Saves before entering Play Mode |
| Save Assets in Play Mode | On | Keeps saving changed assets in Play Mode. Scenes and project settings aren't saved |
| Keep Unsaved Work When Closing | On | Saves changed assets on quit and writes a recovery copy of every scene closed with **Don't Save** |
| Log Saves to the Console | On | Logs the name of each saved file |

## Recovered scenes

A recovery copy is written instead of saving in place when a scene:

- has never been saved, so it has no path
- is read-only on disk, for example a Git LFS lockable file you haven't locked
- is open during an animation preview, where saving would write the previewed pose into the scene
- was closed with **Don't Save** on quit

The copies are in `UserSettings/SaveRescue/RecoveredScenes` and are deleted after 30 days, or when you save the scene. After a crash the **Recovered Scenes** window opens on the next start if there are copies. You can also open it from **Tools > Save Rescue > Recovered Scenes**. **Add to Project** copies the scene into `Assets` and opens it.

## Dynamic fonts

Dynamic TextMeshPro and TextCore font assets count as changed whenever text needs a new glyph. Save Rescue leaves a font unsaved while its generated glyphs and atlas are the only change, so autosaves add no font diffs. A font edited in the Inspector is saved like any other asset.

This works with [Dynamic Font Cleanup](https://github.com/tarragonfly/com.tarragonfly.dynamic-font-cleanup), which clears the generated data on every save. Without the exception, each autosave would clear the glyphs of text that's still on screen. Neither package requires the other.

## Limits

- After a crash you lose the changes made since the last save, up to the timer interval.
- Unsaved changes inside tool windows with their own save button, such as Shader Graph and UI Builder, aren't saved. The same goes for import settings that haven't been applied.
- Read-only assets are skipped with a warning in the Console.
- With **Verify Saving Assets** on in Unity's preferences, Unity asks for confirmation on each autosave.
- Nothing is saved in batch mode or during a player build.

## Development

The package is in `Packages/saverescue`. The rest of the repository is a Unity 6000.0 project with the package embedded and Dynamic Font Cleanup installed. Run the EditMode tests from the Test Runner.
