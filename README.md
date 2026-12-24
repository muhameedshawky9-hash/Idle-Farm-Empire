# Idle Farm Empire

Unity project archive for **Idle Farm Empire 1.1.7-trial/code11**.

- Unity: **6000.3.31f1**
- Render pipeline: Built-in Render Pipeline
- Platform: Android ARM64, Portrait
- World: 3000×3000 Unity units (9 km²)
- Archive contents: `Assets`, `Packages`, `ProjectSettings`, `README.md`, and `MANIFEST.txt` (390 files)
- Excluded: `Library`, `Temp`, `Logs`, `Builds`, `UserSettings`, APK/AAB files, keystores, and secrets

The complete project archive is split under `project-archive/` because it is larger than GitHub's single-file upload limit.

## Reconstruct the project

```bash
cat project-archive/part-*.tar.xz.part > IdleFarmEmpire-Unity-Project-1.1.7-trial.tar.xz
sha256sum IdleFarmEmpire-Unity-Project-1.1.7-trial.tar.xz
tar -xJf IdleFarmEmpire-Unity-Project-1.1.7-trial.tar.xz
```

Expected SHA-256:

```text
cdfd66f1ef062f3dc360218f28e768d7fada07cf630f19a5c63a65e213ae1f25  IdleFarmEmpire-Unity-Project-1.1.7-trial.tar.xz
```

Open the extracted `IdleFarmEmpire` folder with Unity 6000.3.31f1.
