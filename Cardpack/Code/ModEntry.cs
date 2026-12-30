using System;
using System.Threading.Tasks;
using JohnColtonsCardpack.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Nodes;

namespace JohnColtonsCardpack;

/// <summary>
/// Mod entry point for John Colton's Cardpack.
/// Registers the two colorless cards into the Colorless card pool.
/// </summary>
[ModInitializer("Initialize")]
public static class ModEntry
{
    public static void Initialize()
    {
        ModHelper.AddModelToPool<ColorlessCardPool, CardpackSpringCleaningCard>();
        ModHelper.AddModelToPool<ColorlessCardPool, CardpackBurdenBearerCard>();

        // Once the game is up (localization loaded), log each card's id + rendered text so the
        // log proves registration and localization both resolved. Never allowed to break loading.
        TaskHelper.RunSafely(LogCardsWhenReady());
    }

    private static async Task LogCardsWhenReady()
    {
        try
        {
            for (int i = 0; i < 600 && NGame.Instance?.MainMenu == null; i++)
                await Task.Delay(100);

            LogCard<CardpackSpringCleaningCard>();
            LogCard<CardpackBurdenBearerCard>();
        }
        catch (Exception ex)
        {
            Log.Warn($"[JohnColtonsCardpack] startup check failed: {ex.Message}");
        }
    }

    private static void LogCard<T>() where T : CardModel
    {
        CardModel card = ModelDb.Card<T>();
        LocString desc = card.Description;
        card.DynamicVars.AddTo(desc);
        CardPoolModel? colorless = System.Linq.Enumerable.FirstOrDefault(ModelDb.AllCardPools, p => p is ColorlessCardPool);
        bool inPool = colorless != null && System.Linq.Enumerable.Any(colorless.AllCardIds, id => id == card.Id);
        Log.Info($"[JohnColtonsCardpack] {card.Id} -> '{card.Title}' inColorlessPool={inPool} | {desc.GetFormattedText().Replace("\n", " / ")}");
    }
}
