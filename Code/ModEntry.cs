using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Helpers;
using Sts2CustomCards.Testing;
using System;
using System.IO;

namespace Sts2CustomCards;

/// <summary>
/// Mod entry point. Registers every custom card into its card pool.
/// Add new cards in Code/Cards/ and register them here.
/// </summary>
[ModInitializer("Initialize")]
public static class ModEntry
{
    public static void Initialize()
    {
        ModHelper.AddModelToPool<ColorlessCardPool, Cards.ProtectMeSquireCard>();
        ModHelper.AddModelToPool<ColorlessCardPool, Cards.TheFoolCard>();
        ModHelper.AddModelToPool<ColorlessCardPool, Cards.SpringCleaningCard>();
        ModHelper.AddModelToPool<ColorlessCardPool, Cards.BurdenBearerCard>();

        // Test hook: if a marker file exists, run the self-test once the game is up,
        // then delete the marker so a normal launch behaves normally.
        try
        {
            if (File.Exists(CardSelfTest.RequestMarkerPath))
            {
                File.Delete(CardSelfTest.RequestMarkerPath);
                TaskHelper.RunSafely(CardSelfTest.RunAfterStartup());
            }
        }
        catch (Exception)
        {
            // Never let the test hook break mod loading.
        }
    }
}
