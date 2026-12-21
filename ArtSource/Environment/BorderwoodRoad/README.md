# Borderwood road study

## Second study · Western keep and oak grove

Open [BorderwoodKeep.blend](BorderwoodKeep.blend) for the second study and [the comparison gallery](../../../Documentation/ArtDirection/BorderwoodKeep.html) for five matched views. The slider shows the original on the left. Number keys 1–5 select a camera in the gallery.

The original three camera markers are unchanged. In the second file, the portal is on frame 121 and the oak on frame 161. The two additional reference frames are rendered from the first scene with temporary cameras. The original file stays untouched. The terrain, HDR panorama, lights, exposure, render dimensions and source texture paths carry over to the second study.

The grove reuses six lighter meshes across the 119 background trees and has eight near meshes with extra bark folds, branching, ivy and shelf fungi. The mesh assignments are fixed for this composition. The 127 tree placements use 3,524,980 triangles in total, up from 3,408,100. The new gate and tower group uses 594,568 triangles with bevels evaluated. It replaces a group of 58,418 triangles including the old drapes and standard. Counts include repeated placements and exclude the unchanged scene geometry. The main gate leaves remain the original project asset. Superseded architectural modules are hidden in the second file.

The three commands below rebuild the two additional reference views, regenerate the second scene and five renders, then validate the two scenes and ten PNGs. Use the project root as the working directory. Rendering the old views requires the first scene. Save edits to the second scene separately before regenerating it.

```text
blender -b --factory-startup --python-exit-code 1 -P Tools/ArtPipeline/create_borderwood_keep.py -- . --before
blender -b --factory-startup --python-exit-code 1 -P Tools/ArtPipeline/create_borderwood_keep.py -- .
blender -b --factory-startup --python-exit-code 1 -P Tools/ArtPipeline/validate_borderwood_keep.py -- . --renders
```

These are static Blender review assets. Before putting them into Unity, prepare distance levels, bake the fine masonry detail, bind wind materials and check gate clearance and frame times.

## First study · Road and verge

Open [BorderwoodRoad.blend](BorderwoodRoad.blend) in Blender 5.3 from the repository. The scene uses relative paths to the adjacent Scans folder and the project's existing sky, iron and timber textures. Keep these paths together. All geometry is local to this scene.

| Frame | Camera | What to inspect |
| --- | --- | --- |
| 1 | [Game](../../../Documentation/ArtDirection/BorderwoodRoad_Game.png) | Sightline to the gate and legibility of the two wheel tracks. The unobstructed camera uses a 60° vertical field of view, 5 m boom, 20° pitch, 0.6 m target height and 0.48 m shoulder offset. |
| 41 | [Detail](../../../Documentation/ArtDirection/BorderwoodRoad_Detail.png) | Wet clay, fallen leaves, pinnae on the ferns, starwort and the transition to the verge. |
| 81 | [Vista](../../../Documentation/ArtDirection/BorderwoodRoad_Vista.png) | The silhouette of the ruined approach under the Borderwood eclipse. |

Move the playhead to a marker and render a still with F12. The three cameras review one static environment. The earlier [dusk study](../../../Documentation/ArtDirection/BorderwoodDusk.png) uses a different camera and lighting setup.

## Materials

The following sources are [CC0 assets from Poly Haven](https://polyhaven.com/license). Each set includes diffuse colour, OpenGL normal, roughness and height in 2048 × 2048 JPEG format.

| Source | Creator | Application |
| --- | --- | --- |
| [Brown Mud](https://polyhaven.com/a/brown_mud) | Rob Tuytel | Wheel tracks and damp clay |
| [Forest Floor](https://polyhaven.com/a/forest_floor) | eye-candy.xyz | Leaf litter blended across the shoulders |
| [Mossy Rock](https://polyhaven.com/a/mossy_rock) | Rob Tuytel | Boulder and wall materials with box projection. Relief uses the height map to avoid tangent seams. |
| [Bark Brown 02](https://polyhaven.com/a/bark_brown_02) | Rob Tuytel | Trunks, branches and exposed roots |

The `litter` attribute on the terrain mixes the two ground materials. The `wet` attribute darkens the clay and reduces roughness. Both height maps influence vertex positions. Thin horizontal water surfaces meet the displaced track. Lighting uses the project's dusk panorama, a directional key, two warm gate lights and two area lights for the foreground.

## Rebuild

Run from the repository root with Blender 5.3. The draft command writes only previews under `.utmp`. The second command replaces the generated study and three PNGs. Save any hand edits to a separate file first.

```text
blender -b --factory-startup --python-exit-code 1 -P Tools/ArtPipeline/create_borderwood_road.py -- . --draft
blender -b --factory-startup --python-exit-code 1 -P Tools/ArtPipeline/create_borderwood_road.py -- .
blender -b --factory-startup --python-exit-code 1 -P Tools/ArtPipeline/validate_borderwood_road.py -- .
```

The Blender study sets a target for visual density. Unity material conversion, vegetation LODs, camera clearance, traversal, combat visibility and GPU cost need testing before adoption on the playable battlefield.
