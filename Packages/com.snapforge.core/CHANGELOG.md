# Changelog

## [1.0.0]

First stable release. It covers development plans 1 to 5, and the project was renamed to Snap Forge.

### Added
- **Parametric buildings**:
  - Wall drawing on a grid, with snapping to nodes and walls.
  - Wall splitting and removal, plus a height handle.
  - Balconies and walkways.
  - Multiple floors with linked nodes.
  - Generated floors and ceilings.
  - Undo for every action.
- **Openings**:
  - Doors (hinged and sliding), windows and plain openings, with jambs and lintel.
  - Validation and in-scene handles.
  - Runtime doors with Proximity, Interact and Script modes.
  - `Building.FindDoor`, door events and Input System support.
- **Stairs**:
  - Straight, L-shaped, U-shaped and curved stairs.
  - Landings, railings and a collision ramp.
  - Adjustable floor opening.
  - Validation and "Fix automatically".
- **Materials**:
  - Material library and Palette window.
  - Paint tool, per face or per piece, with an eyedropper.
  - Textures detected by file suffix, real-world scale.
  - URP/HDRP adaptation.
- **Finishing**:
  - Mesh baking to assets, with Unbake.
  - Optional conversion of a floor to ProBuilder.
  - Sample scene with a two-floor building.
  - Documentation and a .tgz package.
- Verified on Unity 2022.3.62f2, 6000.0 and 6000.6.
- English editor interface (menus, inspectors, dialogs, sample assets). English and Spanish guides.

### Fixed
- Material adaptation now skips read-only package materials, ignores unloaded scenes and enables `_NORMALMAP` in HDRP.
- `BuildingRenderer` no longer reads the default material name on every face.

### Known limitations
See the corresponding section of the README.
