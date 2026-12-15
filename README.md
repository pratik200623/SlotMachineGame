# 2D Slot Machine Game (Unity 6)

A complete 2D slot machine game built in **Unity 6.7 LTS (`6000.7.0f1`)** using the Universal 2D template, TextMeshPro, the new Unity Input System, and a modular C# / ScriptableObject architecture targeting **WebGL (`1920×1080`)**.

---

## Implemented Features

- **Eased Staggered Reel Spins:** 3 masked vertical reel strips (`RectMask2D`) with quadratic ease-in acceleration, seamless buffer-slot wrapping, staggered left-to-right stop timings (`1.4s`, `1.9s`, `2.4s`), and `EaseOutBack` overshoot-and-bounce settle.
- **Weighted RNG & Controlled Stops:** Per-reel weighted symbol selection (`Cherry = 40`, `Bell = 30`, `Bar = 20`, `Seven = 10`) injected off-screen above the reel mask so target symbols land dead-center with zero visual popping.
- **Animated Mechanical Lever:** Frame-based sprite `AnimationClip` (`LeverPull.anim`) and `AnimatorController` (`LeverAnimator.controller`) triggered on each spin.
- **Betting & Coin Economy:** Starting balance of `1000 G` with `10 G`, `50 G`, and `100 G` bet tiers, automatic bet step-down when balance drops below the active wager, and an **Out of Coins** `1000 G` refill popup.
- **Paytable & Big Win Popup:** Evaluates 3-of-a-kind Big Wins and 2-of-a-kind Small Wins, displaying a celebration modal (`YES` to spin again, `NO` or `X` to dismiss).
- **Retro Arcade Audio + Mute Toggle:** 6 synthesized `.wav` sound effects (`button_click`, `lever_pull`, `reel_spin` loop, ascending-pitch `reel_stop` synced to visual impact, `win_small`, `win_big`) with a top-right `SFX: ON / OFF` toggle.
- **WebGL-Safe UI Win Polish:** Center-row winning symbol scale pulse, golden payline glow bar, smooth `WIN` count-up roll, and a lightweight Canvas sparkle burst on 3-of-a-kind wins.

---

## Controls

| Action | Input |
| :--- | :--- |
| **Spin Reels** | Click the **Red Lever** or press **`Space`** |
| **Select Bet (`10G / 50G / 100G`)** | Click a **Bet Pill** or the **`◀` / `▶`** arrow buttons |
| **Toggle Sound Effects** | Click **`SFX: ON / OFF`** in the top-right corner |
| **Popup Actions** | Click **`YES`**, **`NO`**, or **`X`** |

---

## Paytable & Symbol Weights

| Symbol | RNG Weight | 3-of-a-Kind (Big Win) | 2-of-a-Kind (Reels 1 & 2) |
| :--- | :---: | :---: | :---: |
| **Lucky 7** | `10` | `10×` bet | `1.5×` bet |
| **Triple BAR** | `20` | `6×` bet | `1.5×` bet |
| **Golden Bell** | `30` | `4×` bet | `1.5×` bet |
| **Cherry** | `40` | `3×` bet | `1.5×` bet |

---

## OOP Architecture (`Assets/Scripts/`)

- **`SymbolData`** (`ScriptableObject`): Stores each symbol's `SymbolType` enum, display name, sprite, and base payout multiplier decoupled from reel logic.
- **`SlotRNG`**: Serializable weighted random generator that picks target `SymbolData` stops per reel at spin start (includes an Inspector-only debug override, OFF by default).
- **`ReelController`**: Manages a single `RectMask2D` reel strip, seamless vertical wrapping, ease-in/settle math, impact-synced audio trigger, and center-row symbol queries.
- **`SlotMachineController`**: Central coordinator handling Input System / lever input, spin locking, economy bet deduction, RNG target dispatch, staggered stops, win evaluation, audio, and visual effects.
- **`PaytableEvaluator`**: Pure static evaluator returning an immutable `SpinOutcome` for 3-of-a-kind and 2-of-a-kind combinations.
- **`EconomyManager`**: Owns `Balance`, `CurrentBet`, `LastWin`, affordable bet clamping, and C# state-change events.
- **`SlotUIManager`**: Binds TMP HUD displays, bet pill highlights, spin-time control locking, mute toggle, and the shared Big Win / Out-of-Coins popup.
- **`AudioManager`**: Uses two `AudioSource` components (one-shot SFX with ascending reel-stop pitch + looping spin hum) and mute control.
- **`WinEffectsController`**: Drives Canvas-native symbol pulsing, center payline glow, `WIN` text count-up, and Big Win sparkle bursts.
- **`Editor/` (`SlotMachineSetupTool`, `Step3`–`Step7`)**: Editor-only automation scripts excluded from runtime and WebGL builds.

---

## Project Structure

```text
SlotMachineGame/
├── Assets/
│   ├── Animations/       # LeverPull.anim & LeverAnimator.controller
│   ├── Prefabs/          # SymbolItem.prefab & Symbols/*.asset (ScriptableObjects)
│   ├── Scenes/           # SampleScene.unity
│   ├── Scripts/          # Runtime C# scripts + Editor/ setup utilities
│   ├── Sounds/           # Retro arcade .wav SFX
│   ├── Sprites/          # 2D UI, machine, lever, and symbol sprites
│   └── UI/               # WinSparkle.png UI burst sprite
├── Build/
│   └── WebGL/            # WebGL build output (ready to host or open via local server)
└── ProjectSettings/
```

---

## Running the WebGL Build Locally

Browsers block `file://` WebGL fetches due to CORS, so serve `Build/WebGL/` over HTTP (for example using Python or Node):

```bash
cd Build/WebGL
python -m http.server 8080
```

Then open `http://localhost:8080` in your browser.
