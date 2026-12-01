# Snap Forge

*[Español](README.es.md)*

Parametric building and level builder for the Unity editor. Draw walls on a grid, add floors, doors, windows and stairs, paint materials per face and, whenever you want, bake the result to regular meshes or convert it to ProBuilder.

- Unity 2022.3 or newer (tested on 2022.3.62f2, 6000.0 and 6000.6).
- Render pipelines: Built-in, URP and HDRP (no dependency on their packages).
- No required dependencies. ProBuilder and the Input System are optional.
- Editor interface in English. Spanish guide: [README.es.md](README.es.md).

## Installation

Use one of these three methods.

1. **Git URL** (requires Git). In `Window > Package Manager > + > Install package from git URL...`, enter:

   ```
   https://github.com/Sttloch/Snap-Forge.git?path=/Packages/com.snapforge.core
   ```

2. **.tgz file**. Download `com.snapforge.core-1.0.0.tgz` (or build it with `tools/pack.sh`). Then use `Window > Package Manager > + > Install package from tarball...`.

3. **Folder**. Copy the `com.snapforge.core` folder into your project's `Packages/` folder.

To import the sample scene, go to `Package Manager > Snap Forge > Samples > Sample Building > Import`.

## Getting started

1. `GameObject > Snap Forge > Building` creates a building. When it is selected, the Snap Forge overlay appears in the Scene view. The Inspector shows its floors and settings.
2. **Walls**: press "Draw Walls" and click to place points. Click the first point to close the outline; floors and ceilings are generated automatically. Esc, Enter or a double-click ends the chain.
3. **Floors**:
   - "+ Floor" adds a floor on top, copying the outer outline.
   - "- Floor" removes the top floor.
   - While a floor is active, the floors above it are hidden as you edit.
4. **Openings**: the Door, Window and Empty buttons enable the Openings tool. Hover over a wall to check the fit (green means it fits, red means it does not), then click to place.
5. **Stairs**: the Stair button enables the Stairs tool. Click the route points and press Enter. The stairs need a floor above them.
6. **Painting**:
   1. Open `Window > Snap Forge > Palette`.
   2. Create the default library.
   3. Pick a material and use the Paint tool.

Everything can be undone with Ctrl+Z.

## Tool reference

### Walls

| Action | Effect |
| --- | --- |
| Click | Adds a point (snaps to nearby nodes and walls). |
| Click the first point | Closes the outline. |
| Esc / Enter / double-click | Ends the chain. |
| Backspace while drawing | Removes the last point. |
| Ctrl (Cmd on Mac) | No grid and no wall snapping. |
| Shift while drawing | 15-degree angle steps. |
| Double-click a wall | Splits it in two (T-junction). |
| Shift+click a wall | Selects it (thickness, height, height handle). |
| Delete or "Remove Wall" | Removes the selected wall and merges the rooms. |
| Drag a node | Moves it; linked corners move on every floor. Dropping it on another node merges them. |

A segment with height 0 is an edge without a wall, used for a walkway or a balcony without a parapet. An outer outline with low segments makes a balcony, which gets a floor but no ceiling. "Unlink Node" gives one floor its own corner, which lets you build an overhang.

### Openings

- Click a wall to place the opening. Its center snaps to 0.1 m; hold Ctrl to turn snapping off.
- Click an opening to select it, then drag it along the wall or onto another wall.
- The yellow handles set the width, height and sill height. Doors have no sill. The minimum size is 0.3 m.
- Delete or Backspace removes the selected opening; Esc deselects it.
- If the wall gets shorter and the opening no longer fits, it turns red and shows the reason. It becomes valid again when the wall is lengthened.

### Stairs

- Click the route points, then press Enter or double-click to finish.
- Shift+click on a middle point makes a curved flight, with fan-shaped steps.
- A 90-degree corner creates a landing; two corners create two landings.
- Backspace removes the last point, Esc cancels and Ctrl turns the grid off.
- Selected stairs show their route, width, riser, tread, railings, collision ramp and opening settings.

### Paint

| Action | Effect |
| --- | --- |
| Click | Paints the face under the cursor. |
| Shift+click | Paints the whole piece: a full wall, a floor with its ceiling and edges, a staircase, and so on. |
| Alt+click | Eyedropper: picks up the face's material. Alt+drag still orbits the view. |
| Esc | Exits the tool. |

Each click is a single Ctrl+Z step.

## Doors at runtime

Each door has an activation mode:

- **Proximity** opens the door when an object with the configured tag (default `Player`) comes close, and closes it when that object moves away. With "Any Object", any collider opens it.
- **Interact** opens the door with a key (default E). When "Opens Both Ways" is on, the key works from both sides. This mode works with both the legacy Input Manager and the Input System. With the Input System, the gamepad west button (X / Square) also opens the door.
- **Script** means the door only opens from code.

From code, find a door by its opening id. The door's Inspector has a "Copy Id" button.

```csharp
var door = building.FindDoor("<id>");   // null if missing or not generated
door.Open();   // Close(), Toggle(), Unlock()
door.Locked = true;
```

Doors are regenerated whenever the building changes. Call `FindDoor` again each time you need a door instead of keeping the reference.

- **Events**: `onOpened` and `onClosed`, set in the Inspector or through code on `Door`.
- **Custom leaf**: you can use your own prefab as the door leaf. Snap Forge scales it to fit the opening.

## Stairs: validation and character

Invalid stairs turn red, and the Inspector shows the reason. The possible reasons are:

- The route is invalid because its turns are too tight.
- The arrival or departure is blocked.
- Steps collide with walls, doors or other stairs.
- The floor opening crosses a wall.

Settings and behavior:

- **"Auto Fix"** searches for a nearby valid route.
- **Floor opening**: two settings control the hole cut in the floor above.
  - "Headroom", from 1.5 to 4 m, shows "Character up to X m".
  - "Hole Margin", from 0 to 1 m, has a handle in the Scene view.
- **Collision ramp**: the steps have no collider on their treads. The surface the character walks on is an invisible ramp. A default `CharacterController` (radius 0.5, height 2) works with the ramp enabled and a width of 1.2 m or more.
- **2.7 m floors**: the floor opening extends past the front of the stairs, and the ramp must stay enabled to climb.

## Materials

- **Library** (`MaterialLibrary`): create a default library from the Palette (`Assets/SnapForge/Materials`). Then assign it in the building's "Library" field.
- **Textures by suffix**: drag several textures onto the Palette and a single material is created. Recognized suffixes include `_BaseColor`, `_Albedo`, `_Diffuse`, `_Normal`, `_Rough`, `_Metallic`, `_AO` and `_Height`, with either `_` or `-` as the separator.
- **Real-world scale**: each material has a real size in meters, so textures tile instead of stretching.
- **Roughness vs smoothness**: Unity uses smoothness, not roughness, so a `_Rough` map is not the same as a smoothness map. If the result looks too shiny or too matte, invert the map or adjust the material by hand.
- **Render pipeline**: `Tools > Snap Forge > Adapt Materials to Render Pipeline` converts the library materials to the URP or HDRP Lit shader. It carries over color, tiled texture and normal map.
  - Read-only materials inside `Packages/` are skipped. Copy the library to `Assets/` first.
  - A library with `adaptToPipeline` enabled also adapts itself when a scene opens.
- **Glass**: the glass material is created at runtime. For reliable results in builds and in HDRP, assign your own transparent material to `glassMaterial` on the `BuildingRenderer`.

## Baking and ProBuilder

- **Bake meshes** (in the building's Inspector):
  - Saves the generated meshes as assets in `Assets/SnapForge/Baked/{building name}` and stops regenerating the building.
  - "Unbake" returns the building to parametric mode. You can keep or delete the saved assets.
  - It asks for confirmation and can be undone.
- **Convert active floor to ProBuilder**: `GameObject > Snap Forge > Convert Active Floor to ProBuilder`.
  - The menu item only appears when the ProBuilder package is installed.
  - The floor becomes editable with ProBuilder and is no longer generated from the building data.
  - It asks for confirmation and can be undone.

Without ProBuilder, everything else works the same.

## Known limitations

- Glass generated at runtime may look opaque in builds or in HDRP. Assign your own material to `glassMaterial`.
- Identical stair cores cannot be stacked, for example stairs from floor 0 to 1 and from 1 to 2 in the same spot. The second one is marked invalid.
- A partial overhang may show a hole when seen from below.
- With 2.7 m floors, the collision ramp must be enabled to climb with the default `CharacterController`.
- Adapting the library and sample materials to URP/HDRP is not tested in CI. Use the adaptation menu and check the result.
- Roughness maps are not the same as smoothness (see Materials).
- Floors converted to ProBuilder have these limits:
  - Per-floor visibility does not hide them.
  - They no longer follow later changes to the building data.
  - "− Floor" does not delete the converted object.
- Undoing a bake, or baking again, leaves orphaned or duplicate mesh assets in the bake folder.
- A duplicated baked building shares assets with the original. Unbaking one with asset deletion breaks the other.
- Converting or baking does not copy custom scripts from door or window leaf prefabs.
- If your project does not use the Input System, Unity may warn about a missing reference in the sample assembly. The warning is harmless.

## Compatibility

| | |
| --- | --- |
| Unity | 2022.3 or newer; tested on 2022.3.62f2, 6000.0 and 6000.6. |
| Pipelines | Built-in, URP, HDRP (shaders looked up by name). |
| Input System | Optional; detected automatically. |
| ProBuilder | Optional; enables conversion. |

## More information

Repository: https://github.com/Sttloch/Snap-Forge. Changes: [CHANGELOG.md](CHANGELOG.md).
