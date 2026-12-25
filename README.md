# Japanese Isekai Anime Horde-Survivor (Unity 6 URP)

Playable 3D top-down/isometric bullet-heaven action roguelite built for **Unity 6 (URP)** featuring cel-shaded 4-to-5 head semi-chibi anime art, **1P & 2P Local Co-Op**, **Gamepad / Steam Deck / Steam Controller support**, **Evolving Chibi Spirit Familiars**, **6 Tag-Synergy Skills**, **Kill-Paced Demon Rift Obelisks & Multi-Phase Stage Boss**, **Post-Boss 3-Portal Loop (Extract / Endless / Overlord Rush)**, and **Guild/Sanctuary Meta-Progression**.

---

## Automated PC Installation (Windows)

1. Open **Unity Hub** and create a new **Unity 6 Universal 3D (URP)** project.
2. Clone this repo on your PC and double-click **`install_into_unity.bat`** (or run PowerShell):
   ```powershell
   .\install_into_unity.ps1 -UnityProjectPath "C:\Path\To\Your\Unity6Project"
   ```
   The installer automatically copies `Assets/_Game`, `Art_Concepts`, and `Scripts_Blender` into your project and ensures `com.unity.inputsystem` is added to `Packages/manifest.json`.
3. In Unity 6, click:
   **`IsekaiSurvivors → 2. Build Complete Playable Scene (Hub + Arena)`**
   *(Automatically generates all ScriptableObjects, 5 URP Toon materials, procedural animations, 1P/2P Co-Op wiring, and runs the Validator).*
4. Press **Play**!

---

## Controls (1P & 2P Local Co-Op)

| Scheme | Move | Dash | Interact | Level-Up Draft | Reroll / Lock / Banish |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **`Keyboard_P1`** | `WASD` | `Space` | `E` | `1 / 2 / 3` | `R` / `T` / `B` |
| **`Keyboard_P2`** | `IJKL` | `Right Shift` / `Enter` | `O` / `U` | `7 / 8 / 9` | `P` / `[` / `]` |
| **`Gamepad` / Steam Deck** | `Left Stick` / `D-Pad` (`Right Stick` Aim) | `A` / `RT` | `X` | `D-Pad` + `A` | `LB` / `RB` / `Y` |
