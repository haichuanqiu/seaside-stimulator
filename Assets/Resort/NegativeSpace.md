# Directional negative space

Net beds keep their existing free placement, height, yaw rotation and scale controls.
Once committed, contact with a floor triggers a complete hole through that receiver's
thickness. Moving, rotating, deleting, undoing or loading layouts recomputes the
result from the original geometry. Placement previews never modify the floor.

## Add another kind of cutter

1. Attach `NegativeSpaceSource` to the item's prefab or procedural root. Add this
   item to the catalog as usual. Geometry, rather than item ID, drives the cutting
   system; the net is only one configured source.
2. Create **Coral Atelier / Negative Space Profile** in the Project asset menu and
   assign it to the source. Or supply `axis`, `contactDepth`, and `contours` directly
   from a procedural builder, as `NegativeSpaceSource.AddNet` does.
3. Select exactly one local extrusion axis: X, Y, or Z. For Y, contour coordinates
   map to X/Z; for Z they map to X/Y; for X they map to Y/Z. The item transform maps
   the profile into the world. A net uses Y. A wall-facing cutter can use Z.
4. Define the contour points in item-local units. Concave outlines, multiple
   disconnected outlines and nested loops are supported. Nested loops use even-odd
   filling, so an inner loop retains a material island. Approximate circles and
   curves with polygon samples. Different items' cuts are unioned, never XORed.
5. `contactDepth` is the finite overlap band that triggers a cut. It is **not** the
   drilling depth. Once triggered, the contour is subtracted from the entire
   receiver extrusion, including the underside and collision mesh.

## Receivers

`CuttableSolid` is for extruded architectural panels. Its `axis` is the panel's
local extrusion/thickness axis. Current floors, seams, boardwalk layers, floating
floors and generated module floors/roofs are registered automatically by
`ResortGeometry.Part`; generated wall panels register with Z for future horizontal
sources. The current window placement tool continues using its existing wall-hole
data and workflow.

Add `CuttableSolid` to new panel prefabs or call `CuttableSolid.Register` from new
builders. Receivers currently use the original mesh bounds as a rectangular
extrusion: do not register arbitrary organic meshes and expect volumetric CSG.
The source direction must be parallel to the panel extrusion axis. This prevents
a vertical net from accidentally turning into a horizontal wall cutter.

Each result has two caps, outer sides and full-depth hole reveals. Its non-convex
`MeshCollider` uses the same mesh as the renderer. Do not add a convex rigidbody
collider to architectural panels. Original meshes/colliders are retained for exact
restoration. Derived cut meshes are not saved: layouts save the placed items,
and the holes are rebuilt after loading. Profile assets are shared definitions;
per-instance profile changes would require adding their data to the layout schema.

`ResortEditor.LateUpdate` refreshes the registry. Geometry rebuilds only when a
source definition/transform or a receiver transform changes. A `PlacementPreview`
ancestor excludes both sources and receivers from the registry evaluation.

## Dependency and checks

Polygon difference, union and triangulation use **Clipper2** (Angus Johnson), under
the Boost Software License 1.0. Pinned revision and license are in
`ThirdParty/Clipper2/SOURCE.txt` and `LICENSE.txt`.

In Play mode run `Seaside.NegativeSpaceChecks.Run()` to verify rotation, complete
thick-slab penetration from both sides, contact height, overlapping cutters,
restoration, concave profiles, material islands, preview exclusion, horizontal
extension, single-axis restrictions and complete panel removal.
