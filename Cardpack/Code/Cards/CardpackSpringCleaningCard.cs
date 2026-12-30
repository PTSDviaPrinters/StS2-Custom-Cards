using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace JohnColtonsCardpack.Cards;

/// <summary>
/// Spring Cleaning — 2-cost Colorless Skill.
/// Base:     Exhaust exactly 2 cards from your draw pile, then exactly 2 from your discard pile.
/// Upgraded: Exhaust up to 2 cards from each pile (0-2, player confirms).
/// </summary>
public sealed class CardpackSpringCleaningCard : CardModel
{
    public CardpackSpringCleaningCard()
        : base(
            canonicalEnergyCost: 2,
            type: CardType.Skill,
            rarity: CardRarity.Uncommon,
            targetType: TargetType.Self)
    {
    }

    protected override async Task OnPlay(
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay)
    {
        // Base must pick exactly 2 from each pile; upgrade may pick 0-2.
        int minSelect = IsUpgraded ? 0 : 2;
        const int maxSelect = 2;

        await ExhaustFromPile(
            choiceContext,
            PileType.Draw,
            new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, minSelect, maxSelect));

        await ExhaustFromPile(
            choiceContext,
            PileType.Discard,
            new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, minSelect, maxSelect));
    }

    private async Task ExhaustFromPile(
        PlayerChoiceContext choiceContext,
        PileType pileType,
        CardSelectorPrefs prefs)
    {
        List<CardModel> chosen = (await CardSelectCmd.FromCombatPile(
            choiceContext,
            pileType.GetPile(Owner),
            Owner,
            prefs)).ToList();

        foreach (CardModel card in chosen)
        {
            if (card.Pile?.Type == pileType)
                await CardCmd.Exhaust(choiceContext, card);
        }
    }

    protected override void OnUpgrade()
    {
        // Upgrade only relaxes the selection requirement (exactly 2 -> up to 2).
    }
}
