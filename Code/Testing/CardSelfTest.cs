using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using Sts2CustomCards.Cards;

namespace Sts2CustomCards.Testing;

/// <summary>
/// Self-test for the custom cards. Boots a two-player test run (Ironclad + Silent),
/// jumps into a weak encounter, installs a deterministic card selector, then auto-plays
/// each card and asserts the resulting pile state. Results go to cardtest-results.txt.
/// Triggered by the dev console command "cardtest", or automatically at startup when
/// the marker file cardtest.request exists.
/// </summary>
public static class CardSelfTest
{
    public const string ResultsPath =
        "C:/Users/Large Spud/Documents/Toby Slay The Spire 2/cardtest-results.txt";

    public const string RequestMarkerPath =
        "C:/Users/Large Spud/Documents/Toby Slay The Spire 2/cardtest.request";

    /// <summary>
    /// When this marker exists, the run ends in "showcase" mode instead: the two cards are
    /// put into the player's hand and Spring Cleaning is played through the real UI so the
    /// selection screens can be inspected.
    /// </summary>
    public const string ShowcaseMarkerPath =
        "C:/Users/Large Spud/Documents/Toby Slay The Spire 2/cardtest.show";

    /// <summary>
    /// Waits for the game's first scene to exist, then runs the self-test.
    /// Safe to fire-and-forget from mod initialization.
    /// </summary>
    public static async Task RunAfterStartup()
    {
        try
        {
            bool showcase = File.Exists(ShowcaseMarkerPath);
            if (showcase)
                File.Delete(ShowcaseMarkerPath);

            for (int i = 0; i < 900; i++)
            {
                MegaCrit.Sts2.Core.Nodes.NGame? game = MegaCrit.Sts2.Core.Nodes.NGame.Instance;
                // Wait for the real main menu, not just any scene: the startup flow keeps
                // swapping scenes, and it would clobber a run scene we install too early.
                if (game != null && game.MainMenu != null)
                    break;
                await Task.Delay(100);
            }
            await Task.Delay(1000);
            await RunAsync(showcase);
        }
        catch (Exception ex)
        {
            try
            {
                File.AppendAllText(ResultsPath,
                    "STARTUP EXCEPTION: " + ex + Environment.NewLine);
            }
            catch
            {
                // ignored
            }
        }
    }

    private sealed class ScriptedSelector : ICardSelector
    {
        public int Count;

        public Task<IEnumerable<CardModel>> GetSelectedCards(
            IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            List<CardModel> list = options.ToList();
            int want = Math.Clamp(Count, minSelect, maxSelect);
            want = Math.Min(want, list.Count);
            return Task.FromResult<IEnumerable<CardModel>>(list.Take(want).ToList());
        }

        public CardRewardSelection GetSelectedCardReward(
            IReadOnlyList<CardCreationResult> options,
            IReadOnlyList<CardRewardAlternative> alternatives)
        {
            return new CardRewardSelection { card = options.FirstOrDefault()?.Card, alternative = null };
        }
    }

    public static async Task RunAsync(bool showcase = false)
    {
        List<string> log = new();
        int pass = 0;
        int fail = 0;

        void Say(string line) => log.Add(line);

        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++;
            else fail++;
            Say($"  [{(ok ? "PASS" : "FAIL")}] {name} :: {detail}");
        }

        IDisposable? selectorScope = null;
        try
        {
            Say("=== StS2 Custom Cards self-test ===");
            Say("Started: " + DateTime.Now.ToString("u"));

            // ---- 1. registration / localization ----
            Say("[1] Pool registration + localization");
            CardPoolModel? colorless = ModelDb.AllCardPools
                .FirstOrDefault(p => p is ColorlessCardPool);

            Check("colorless pool exists", colorless != null,
                colorless == null ? "no ColorlessCardPool found" : colorless.Title);

            bool inPool = colorless != null
                          && colorless.AllCardIds.Contains(ModelDb.Card<SpringCleaningCard>().Id)
                          && colorless.AllCardIds.Contains(ModelDb.Card<BurdenBearerCard>().Id);
            Check("both cards registered in Colorless pool", inPool,
                "ids: " + string.Join(", ",
                    colorless?.AllCardIds
                        .Where(id => id.Entry.Contains("SPRING_CLEANING") || id.Entry.Contains("BURDEN_BEARER"))
                        .Select(id => id.Entry) ?? Array.Empty<string>()));

            foreach (CardModel model in new CardModel[]
                     { ModelDb.Card<SpringCleaningCard>(), ModelDb.Card<BurdenBearerCard>() })
            {
                string desc;
                try
                {
                    // Real rendering injects DynamicVars before formatting (CardModel.GetDescriptionForPile),
                    // so do the same or {Cards} blows up in SmartFormat.
                    MegaCrit.Sts2.Core.Localization.LocString loc = model.Description;
                    model.DynamicVars.AddTo(loc);
                    desc = loc.GetFormattedText();
                }
                catch (Exception ex) { desc = "<loc error: " + ex.Message + ">"; }
                Check($"loc for {model.Id.Entry}", !desc.StartsWith("<loc error"),
                    desc.Replace("\n", " | "));
            }

            // ---- 2. two-player test run ----
            Say("[2] Building 2-player test run");
            if (RunManager.Instance.DebugOnlyGetState() != null)
            {
                Say("  ABORT: a run is already in progress; restart the game to run the self-test.");
                return;
            }

            Player p1 = Player.CreateForNewRun(ModelDb.Character<Ironclad>(), UnlockState.all, 1UL);
            Player p2 = Player.CreateForNewRun(ModelDb.Character<Silent>(), UnlockState.all, 2UL);
            RunState state = RunState.CreateForTest(new[] { p1, p2 }, seed: "CARDTEST");
            RunManager.Instance.SetUpTest(state, new NetSingleplayerGameService(),
                disableCombatStateSync: true, shouldSave: false);
            RunManager.Instance.GenerateRooms();

            // Wire up the run scene the same way the game's own debug bootstrapper does,
            // otherwise the room-entry code has no screens/UI to work with.
            await MegaCrit.Sts2.Core.Assets.PreloadManager.LoadRunAssets(
                state.Players.Select(p => p.Character));
            await MegaCrit.Sts2.Core.Assets.PreloadManager.LoadActAssets(state.Acts[0]);
            await RunManager.Instance.FinalizeStartingRelics();
            RunManager.Instance.Launch();
            MegaCrit.Sts2.Core.Nodes.NGame.Instance.RootSceneContainer
                .SetCurrentScene(MegaCrit.Sts2.Core.Nodes.NRun.Create(state));
            for (int i = 0; i < 100; i++)
            {
                if (MegaCrit.Sts2.Core.Nodes.NRun.Instance != null) break;
                await Task.Delay(50);
            }
            await RunManager.Instance.SetActInternal(0);
            Say($"  run scene loaded: players={state.Players.Count} seed={state.Rng.Seed}" +
                $" nrun={(MegaCrit.Sts2.Core.Nodes.NRun.Instance != null)}");

            EncounterModel? encounter = ModelDb.AllEncounters
                .FirstOrDefault(e => e.Id.Entry == "NIBBITS_WEAK")
                ?? ModelDb.AllEncounters.FirstOrDefault(e => e.RoomType == RoomType.Monster);
            if (encounter == null)
            {
                Say("  ABORT: no monster encounter available.");
                return;
            }
            Say("  encounter: " + encounter.Id.Entry);
            await RunManager.Instance.EnterRoomDebug(
                RoomType.Monster, MegaCrit.Sts2.Core.Map.MapPointType.Unassigned,
                encounter.ToMutable(), showTransition: false);

            CombatState? cs = null;
            for (int i = 0; i < 200 && cs == null; i++)
            {
                await Task.Delay(50);
                cs = CombatManager.Instance.DebugOnlyGetState();
            }
            if (cs == null)
            {
                Say("  ABORT: combat state never appeared.");
                return;
            }

            for (int i = 0; i < 200; i++)
            {
                if (cs.CurrentSide == CombatSide.Player && CombatManager.Instance.IsInProgress) break;
                await Task.Delay(50);
            }
            // Let the combat room UI finish building and the opening hand finish drawing.
            // The turn-start draw races with anything we do to the piles, so wait it out.
            for (int i = 0; i < 400; i++)
            {
                int h1 = p1.PlayerCombatState?.Hand.Cards.Count ?? 0;
                int h2 = p2.PlayerCombatState?.Hand.Cards.Count ?? 0;
                if (MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom.Instance != null && h1 >= 5 && h2 >= 5)
                    break;
                await Task.Delay(50);
            }
            await Task.Delay(1000);
            Say($"  combat ready: side={cs.CurrentSide} players={cs.Players.Count}" +
                $" hand1={p1.PlayerCombatState?.Hand.Cards.Count} hand2={p2.PlayerCombatState?.Hand.Cards.Count}" +
                $" nrun={(MegaCrit.Sts2.Core.Nodes.NRun.Instance != null)}" +
                $" combatRoom={(MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom.Instance != null)}" +
                $" room={RunManager.Instance.DebugOnlyGetState()?.CurrentRoom?.RoomType}");

            // Deterministic selections, no UI.
            ScriptedSelector selector = new();
            selectorScope = CardSelectorStack.SetTestSelector(selector);

            // ---- helpers ----
            CardPile Pile(Player p, PileType t) => t.GetPile(p);

            async Task<List<CardModel>> SpawnFillers(
                Player p, PileType pileType, int count, string label)
            {
                List<CardModel> made = new();
                for (int i = 0; i < count; i++)
                {
                    CardModel filler = cs.CreateCard(ModelDb.Card<DefendIronclad>(), p);
                    await CardPileCmd.Add(filler, pileType, CardPilePosition.Top, null, skipVisuals: true);
                    made.Add(filler);
                }
                Say($"    added {count} filler cards to {p.NetId}'s {pileType} ({label})");
                return made;
            }

            async Task<CardModel> SpawnCard<T>(Player p, bool upgraded) where T : CardModel
            {
                CardModel card = cs.CreateCard(ModelDb.Card<T>(), p);
                if (upgraded) CardCmd.Upgrade(card);
                await CardPileCmd.Add(card, PileType.Hand, CardPilePosition.Bottom, null, skipVisuals: true);
                return card;
            }

            // ---- 3. Spring Cleaning, base (must pick exactly 2 from each pile) ----
            Say("[3] Spring Cleaning (base): exhaust exactly 2 from draw + 2 from discard");
            await PlayerCmd.GainEnergy(5, p1);
            await SpawnFillers(p1, PileType.Draw, 3, "spring base/draw");
            await SpawnFillers(p1, PileType.Discard, 3, "spring base/discard");

            selector.Count = 2;
            CardModel spring = await SpawnCard<SpringCleaningCard>(p1, upgraded: false);
            int drawB = Pile(p1, PileType.Draw).Cards.Count;
            int discB = Pile(p1, PileType.Discard).Cards.Count;
            int exhB = Pile(p1, PileType.Exhaust).Cards.Count;
            await CardCmd.AutoPlay(new BlockingPlayerChoiceContext(), spring, null,
                AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
            int drawA = Pile(p1, PileType.Draw).Cards.Count;
            int discA = Pile(p1, PileType.Discard).Cards.Count;
            int exhA = Pile(p1, PileType.Exhaust).Cards.Count;

            Say($"    piles draw {drawB}->{drawA}, discard {discB}->{discA}, exhaust {exhB}->{exhA}");
            Check("base: draw pile lost exactly 2", drawB - drawA == 2, $"{drawB} -> {drawA}");
            Check("base: discard net -1 (2 exhausted, played card lands there)",
                discB - discA == 1, $"{discB} -> {discA}");
            Check("base: exhaust pile gained exactly 4", exhA - exhB == 4, $"{exhB} -> {exhA}");
            Check("base: played card went to discard (not exhaust)",
                spring.Pile?.Type == PileType.Discard, "pile=" + (spring.Pile?.Type.ToString() ?? "null"));

            // ---- 4. Spring Cleaning, upgraded (may pick 0-2 from each pile) ----
            Say("[4] Spring Cleaning (upgraded): partial pick, 1 from each pile");
            await PlayerCmd.GainEnergy(5, p1);
            await SpawnFillers(p1, PileType.Draw, 2, "spring up/draw");
            await SpawnFillers(p1, PileType.Discard, 2, "spring up/discard");

            selector.Count = 1;
            CardModel springUp = await SpawnCard<SpringCleaningCard>(p1, upgraded: true);
            drawB = Pile(p1, PileType.Draw).Cards.Count;
            discB = Pile(p1, PileType.Discard).Cards.Count;
            exhB = Pile(p1, PileType.Exhaust).Cards.Count;
            await CardCmd.AutoPlay(new BlockingPlayerChoiceContext(), springUp, null,
                AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
            drawA = Pile(p1, PileType.Draw).Cards.Count;
            discA = Pile(p1, PileType.Discard).Cards.Count;
            exhA = Pile(p1, PileType.Exhaust).Cards.Count;

            Say($"    piles draw {drawB}->{drawA}, discard {discB}->{discA}, exhaust {exhB}->{exhA}");
            Check("upgraded: draw pile lost exactly 1", drawB - drawA == 1, $"{drawB} -> {drawA}");
            Check("upgraded: discard unchanged (1 exhausted, played card lands there)",
                discB - discA == 0, $"{discB} -> {discA}");
            Check("upgraded: exhaust pile gained exactly 2", exhA - exhB == 2, $"{exhB} -> {exhA}");

            Say("[5] Spring Cleaning (upgraded): pick 0 from each pile");
            await PlayerCmd.GainEnergy(5, p1);
            await SpawnFillers(p1, PileType.Draw, 2, "spring 0/draw");
            await SpawnFillers(p1, PileType.Discard, 2, "spring 0/discard");

            selector.Count = 0;
            CardModel springUp2 = await SpawnCard<SpringCleaningCard>(p1, upgraded: true);
            drawB = Pile(p1, PileType.Draw).Cards.Count;
            discB = Pile(p1, PileType.Discard).Cards.Count;
            exhB = Pile(p1, PileType.Exhaust).Cards.Count;
            await CardCmd.AutoPlay(new BlockingPlayerChoiceContext(), springUp2, null,
                AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
            drawA = Pile(p1, PileType.Draw).Cards.Count;
            discA = Pile(p1, PileType.Discard).Cards.Count;
            exhA = Pile(p1, PileType.Exhaust).Cards.Count;

            Say($"    piles draw {drawB}->{drawA}, discard {discB}->{discA}, exhaust {exhB}->{exhA}");
            Check("upgraded: choosing zero leaves draw pile alone", drawB - drawA == 0, $"{drawB} -> {drawA}");
            Check("upgraded: choosing zero exhausts nothing", exhA - exhB == 0, $"{exhB} -> {exhA}");
            Check("upgraded: discard only gained the played card", discA - discB == 1, $"{discB} -> {discA}");

            // ---- 6. Burden Bearer (status transfer between players) ----
            Say("[6] Burden Bearer: take up to 5 Status cards from a teammate");
            List<CardModel> allyStatuses = new();
            string[] statusNames = { "DAZED", "SLIMED", "WOUND", "BURN", "DAZED", "SLIMED" };
            for (int i = 0; i < statusNames.Length; i++)
            {
                CardModel? template = ModelDb.AllCards
                    .FirstOrDefault(c => c.Id.Entry == statusNames[i]);
                if (template == null)
                {
                    Say("    missing status template " + statusNames[i]);
                    continue;
                }
                CardModel status = cs.CreateCard(template, p2);
                PileType pileType = i switch
                {
                    0 or 1 => PileType.Draw,
                    2 or 3 => PileType.Discard,
                    _ => PileType.Hand
                };
                await CardPileCmd.Add(status, pileType, CardPilePosition.Top, null, skipVisuals: true);
                allyStatuses.Add(status);
            }
            Say($"    seeded {allyStatuses.Count} status cards into player 2");

            int allyStatusesBefore = p2.PlayerCombatState!.AllCards
                .Count(c => c.Type == CardType.Status);
            int myDrawBefore = Pile(p1, PileType.Draw).Cards.Count;
            int myStatusBefore = p1.PlayerCombatState!.AllCards.Count(c => c.Type == CardType.Status);

            await PlayerCmd.GainEnergy(5, p1);
            selector.Count = 10; // asks for more than the cap; card must clamp to 5
            CardModel burden = await SpawnCard<BurdenBearerCard>(p1, upgraded: false);
            await CardCmd.AutoPlay(new BlockingPlayerChoiceContext(), burden, p2.Creature,
                AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);

            int allyStatusesAfter = p2.PlayerCombatState!.AllCards
                .Count(c => c.Type == CardType.Status);
            int myDrawAfter = Pile(p1, PileType.Draw).Cards.Count;
            int myStatusAfter = p1.PlayerCombatState!.AllCards.Count(c => c.Type == CardType.Status);
            int transferred = allyStatuses.Count(c => c.Owner == p1);

            Check("burden: ally lost 5 status cards", allyStatusesBefore - allyStatusesAfter == 5,
                $"{allyStatusesBefore} -> {allyStatusesAfter}");
            Check("burden: cap of 5 enforced (6 available)", transferred == 5, $"transferred {transferred}");
            Check("burden: my draw pile grew by 5", myDrawAfter - myDrawBefore == 5,
                $"{myDrawBefore} -> {myDrawAfter}");
            Check("burden: my status count grew by 5", myStatusAfter - myStatusBefore == 5,
                $"{myStatusBefore} -> {myStatusAfter}");
            Check("burden: exactly 5 seeded statuses now owned by player 1", transferred == 5,
                $"transferred {transferred}/{allyStatuses.Count} (owners: " +
                string.Join(",", allyStatuses.Select(c => c.Owner.NetId)) + ")");
            Check("burden: the untransferred status is still owned by player 2",
                allyStatuses.Count(c => c.Owner == p2) == allyStatuses.Count - 5,
                $"{allyStatuses.Count(c => c.Owner == p2)} still with player 2");

            Say($"[done] {pass} passed, {fail} failed");
            File.WriteAllLines(ResultsPath, log);

            if (showcase)
            {
                Say("[showcase] dropping the scripted selector and using the real UI");
                selectorScope?.Dispose();
                selectorScope = null;

                CardModel sc = cs.CreateCard(ModelDb.Card<SpringCleaningCard>(), p1);
                await CardPileCmd.Add(sc, PileType.Hand, CardPilePosition.Bottom, null, skipVisuals: false);
                CardModel bb = cs.CreateCard(ModelDb.Card<BurdenBearerCard>(), p1);
                await CardPileCmd.Add(bb, PileType.Hand, CardPilePosition.Bottom, null, skipVisuals: false);
                await PlayerCmd.GainEnergy(10, p1);
                Say("[showcase] hand now holds Spring Cleaning + Burden Bearer; opening the draw-pile selection");
                File.WriteAllLines(ResultsPath, log);

                // Real UI path: no selector, so the game shows the actual selection screen.
                await CardCmd.AutoPlay(new BlockingPlayerChoiceContext(), sc, null);
                Say("[showcase] Spring Cleaning finished playing");
            }
        }
        catch (Exception ex)
        {
            Say("EXCEPTION: " + ex);
            fail++;
        }
        finally
        {
            selectorScope?.Dispose();
            try
            {
                File.WriteAllLines(ResultsPath, log);
            }
            catch (Exception ex)
            {
                Godot.GD.PrintErr("[CARDTEST] could not write results: " + ex.Message);
            }
            foreach (string line in log)
                Godot.GD.Print("[CARDTEST] " + line);
        }
    }
}
