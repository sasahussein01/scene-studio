# Scene Studio

A mobile 3D editor for Android, built with Unity 6000.0.64f1 (IL2CPP, arm64-v8a, portrait).

Layout out city blocks and roads, place primitives or imported models, and export the scene as
glTF-Binary (.glb) for another engine.

## What is in v1

- Viewport: one-finger drag orbits, two-finger drag pans, pinch zooms. Grid floor, neutral sky.
- Primitive library: cube, sphere, cylinder, plane, pyramid, torus, with procedural line icons.
  Tapping one drops it in front of the camera.
- Selection: tap an object to select, tap empty space to deselect.
- Gizmos: move arrows, rotate rings, scale boxes on all three axes, dragged with a finger.
- Bottom toolbar: Move, Rotate, Scale, Material, Copy, Hide, Delete, Group, Export.
- Material sheet: eight colour swatches, texture slot (loads a PNG/JPG from the device),
  reflection and transparency sliders.
- Import: GLB/glTF from the device into the scene (glTFast 6.21.0, runtime import).
- Export: whole scene to .glb (glTFast runtime export, binary glTF 2.0) and to .obj.
- Projects: save and reopen locally with a thumbnail, date and size on the start page.
- Sketchfab page: search the public v3 API, thumbnails and names. Pulling a model needs your own
  API token (paste it in the Sketchfab page) and the model must be marked downloadable.

## Build

```
~/Unity/Hub/Editor/6000.0.64f1/Editor/Unity -batchmode -quit -nographics \
  -projectPath . -executeMethod BuildScript.BuildAndroid -logFile build.log
```

Output: `Build/scenestudio.apk`, package `com.mostafa.scenestudio`, debug-signed, arm64-v8a only.

Note: on a 2 GB machine the Gradle daemon heap has to be capped. The Android module's
`OpenJDK/bin/java` is wrapped to rewrite `-Dorg.gradle.jvmargs=-Xmx4096m` to `-Xmx1024m`.

## Shader inclusion (build note)

`Assets/Editor/BuildScript.cs` has three entry points:

- `ExportAndroidProject` / `BuildAndroid`: pins the three runtime glTF shaders into
  Always Included Shaders. This is the shipped configuration (v1.5.0, 47.2 MB APK).
  Full variant coverage, costs about 20 MB.
- `ExportAndroidProjectUnpinned`: removes every glTF shader from Always Included and
  relies on `Assets/Resources/Materials/MatGltfDefault.mat`, which uses
  `glTF/PbrMetallicRoughness`, to keep the shader in the build. Measured 2026-12-08:
  APK 27,495,449 bytes, `assets/bin/Data` 36 MB against 65 MB pinned, and the shader
  is really in the build (`Data/99fa998bbbed3408aafa652b466d261d` holds
  `glTF/PbrMetallicRoughness`, `globalgamemanagers` references it once, and
  `glTF/Unlit` and `glTF/PbrSpecularGlossiness` are absent). **Unproven on a device:**
  the reference material only forces the variants a plain white opaque material uses,
  so a textured model with a normal map, a metallic-gloss model or a transparent one
  can hit a variant that was never compiled and render magenta. Not shipped.
- `ExportAndroidProjectPinOne`: pins only `glTF/PbrMetallicRoughness`. Not measured;
  that export was OOM-killed while compiling its ShadowCaster variants (24,064 full
  variants, 4,992 after stripping).

Shader compilation is the memory landmine on a 2 GB box. One pinned glTF shader's
variant set is enough to OOM-kill the editor, so a cold-cache build that touches
shaders can die for reasons that have nothing to do with the code.

## Headless smoke test

```
~/Unity/Hub/Editor/6000.0.64f1/Editor/Unity -batchmode -nographics \
  -projectPath . -executeMethod SmokeEdit.Run -logFile smoke.log
```

Adds primitives, cycles the gizmo modes, saves and reloads a project, exports OBJ and GLB, then
parses the GLB back.
