# Still Here

A first-person, single-player stealth horror game for Windows. You are the regular cleaner covering an overnight house-sitting shift. Someone else has the run of the house.

## Play in Unity

1. Extract the archive. In Unity Hub, choose **Add project from disk** and select the folder containing `Assets`, `Packages`, and `ProjectSettings`.
2. Open with Unity **6000.6.3f1**. Open **Assets/Scenes/NightShift.unity**, enter Play mode, and click **Clock in**.
3. Hold **Tab** to check the shift sheet. Aim at a chore or a brass key and hold **E**. Let go to pause a job. Its progress stays with that station.
4. Complete four chores and collect four tagged keys in any order. Unlock the sage-green front door in the entry and step onto the porch.

| Control | Action |
| --- | --- |
| WASD / mouse | Walk / look |
| Left Shift | Run. Running makes more noise. |
| Hold E | Work, pick up a key, or unlock the door |
| F | Toggle flashlight. The battery recharges while the light is off. |
| Hold Tab | View jobs, partial progress, and keys |
| Esc | Pause or resume |

The title and pause screens have volume, sensitivity, brightness, and reduced-flicker settings. Getting caught or escaping leads to a fresh-shift option.

## The house

| West | Centre | East |
| --- | --- | --- |
| Laundry | Linen room | Bedroom |
| Pantry | Dining room | Sitting room |
| Kitchen | Entry and porch | Study |

The stranger walks between room centers independently of job completion. Sight, running, and nearby work can draw attention. Break line of sight and take another doorway while the stranger investigates the last known location.

## Editing and building

Open **Still Here → Bake and validate house** after editing the geometry. This checks all nine room routes and saves navigation data in the scene. On first play, the game can also build its navigation surface from the house colliders. The scene contains editable rooms, furniture, lighting markers, shift stations, and actors. Reusable key, door, and pendant assets are in **Assets/Prefabs**.

**Still Here → Build Windows x64** validates the house and exports to **Builds/Windows/StillHere.exe**. Keep the generated player data and DLLs beside the executable.

The project uses Unity's built-in render pipeline, a custom fullscreen grading shader, the built-in input manager, and Unity navigation. All geometry, surface textures, and synthesized audio were created for this project.

