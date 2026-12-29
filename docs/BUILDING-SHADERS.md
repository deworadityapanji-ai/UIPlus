# Rebuilding the HUD outline shader

`UIPlus/Resources/hudoutline.bundle` holds one shader, `assets/shaders/HudOutline.shader`, and is embedded in the DLL.
Rebuild it only when the shader changes or the game moves to a Unity version that no longer loads it.

1. Make an empty project in the game's Unity version (6000.3.28f1 for game 0.35) and copy the shader into `Assets`.
2. Build it with `BuildPipeline.BuildAssetBundles` as `hudoutline.bundle` for `StandaloneWindows64`, with
   Direct3D 11, Direct3D 12 and Vulkan as graphics APIs.
3. Copy the result over `UIPlus/Resources/hudoutline.bundle`.

If the bundle does not load, UI Plus logs it and the outline covers texts only.
