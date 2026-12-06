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

## Headless smoke test

```
~/Unity/Hub/Editor/6000.0.64f1/Editor/Unity -batchmode -nographics \
  -projectPath . -executeMethod SmokeEdit.Run -logFile smoke.log
```

Adds primitives, cycles the gizmo modes, saves and reloads a project, exports OBJ and GLB, then
parses the GLB back.
