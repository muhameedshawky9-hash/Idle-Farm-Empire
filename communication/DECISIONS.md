# Decisions

## Binding decisions
- Repository remains Public.
- Preserve the existing Unity project and approved systems/assets.
- Unity 6000.3.31f1, Built-in Render Pipeline, Android ARM64, Portrait, minSdk 25, targetSdk 35.
- World is 3000×3000 Unity Units (9 km²), one connected world, no camera-proximity region loading/unloading.
- Trial Free Store is trial-only; commercial prices remain preserved and production activation is compile-blocked.
- No paid or unclear-license assets; no Cartoon/Low-poly final assets.
- No yellow/golden boundaries or opaque overlays over the natural world.
- Review screenshot contents and fix discovered problems before APK delivery.
- PlayMode is not Android proof; report PASS/PARTIAL/FAIL/NOT TESTED from evidence only.
- Never commit secrets, tokens, passwords, signing keys, Library, Temp, Obj, Logs, or build outputs.
- Use branches and Pull Requests for review before merging to `main` when practical.
