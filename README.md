# StS2 Custom Cards

Custom card collection for Slay the Spire 2 — C# mod, built against the vanilla loader (no BaseLib dependency).

## Cards

| Card | Cost | Rarity | Pool | Effect |
|---|---|---|---|---|
| **Protect Me Squire!** | 0 | Uncommon | Colorless | Multiplayer-only. Deal 15 damage to a teammate, then gain 15 Block. Upgrade: Innate. |
| **The Fool** | 2 | Rare | Colorless | Exhaust. Play the last card you played again. Upgrade: also gain 1 Energy. |
| **Spring Cleaning** | 2 | Uncommon | Colorless | Exhaust 2 cards from your draw pile, then 2 from your discard pile. Upgrade: exhaust *up to* 2 from each pile (0-2). |
| **Burden Bearer** | 1 | Uncommon | Colorless | Multiplayer-only. Take up to 5 Status cards from a teammate into your draw pile (they change owner). Upgrade: costs 0. |

## Requirements
- Slay the Spire 2 (tested on v0.114.0)
- .NET 9 SDK

## Build & Install

```bash
dotnet build Sts2CustomCards.csproj -c Release \
  -p:Sts2GameDir="C:/Program Files (x86)/Steam/steamapps/common/Slay the Spire 2" \
  -p:ModsPath="C:/Program Files (x86)/Steam/steamapps/common/Slay the Spire 2/mods/"
```

Copies `dll` + `json` + `pck` into `<game>/mods/Sts2CustomCards/`. Enable the mod in-game (Settings → Mods; first launch shows a consent dialog). Launch through Steam — running the exe directly fails Steamworks init.

## Adding a card
1. Add `Code/Cards/<Name>Card.cs` (extend `CardModel`)
2. Add localization keys in `Sts2CustomCards/localization/eng/cards.json`
3. Register in `Code/ModEntry.cs` with `ModHelper.AddModelToPool<...Pool, NameCard>()`
4. Rebuild — deployment is automatic

## Self-test harness

`Code/Testing/CardSelfTest.cs` boots a two-player test run in-process (Ironclad + Silent, no networking),
jumps into a weak encounter, installs a scripted `ICardSelector`, auto-plays each card through the real
play pipeline and asserts pile state. Results land in `Documents/Toby Slay The Spire 2/cardtest-results.txt`.

Trigger it either way:
- **At startup:** drop a marker file `Documents/Toby Slay The Spire 2/cardtest.request` and launch the game. The marker is consumed on load.
- **In game:** dev console (`` ` `` / Shift+8) → `cardtest`.
- **Showcase mode:** also create `cardtest.show`; after the assertions it puts both cards in hand and opens the *real* selection UI for inspection.

Notes for anyone extending it:
- `RunState.CreateForTest(players, seed)` + `RunManager.SetUpTest(state, new NetSingleplayerGameService(), disableCombatStateSync: true)` gets a 2-player run without netcode.
- `SetUpTest` does not generate rooms → call `RunManager.GenerateRooms()` before `PreloadManager.LoadActAssets`.
- Install the run scene (`NRun.Create(state)`) *after* the game's main menu exists, otherwise the startup flow replaces it and `NRun.Instance` stays null (which makes every card-node visual path NRE).
- Wait for the opening hand to finish drawing (5 cards per player) before touching piles — the turn-start draw races with test code.

## Layout
```
Code/ModEntry.cs                     # [ModInitializer] entry point + registrations
Code/Cards/….cs                      # card implementations
Code/Testing/CardSelfTest.cs         # in-process self-test harness
Code/Testing/CardTestConsoleCmd.cs   # "cardtest" dev console command
Sts2CustomCards/localization/eng/    # localization JSON (packed into .pck at build)
```
