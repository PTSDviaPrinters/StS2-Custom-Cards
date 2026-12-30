using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace JohnColtonsCardpack.Cards;

/// <summary>
/// Burden Bearer — 1-cost (0 when upgraded) Colorless multiplayer Skill.
/// Take up to 5 Status cards out of a teammate's hand / draw pile / discard pile
/// and move them into your own draw pile (ownership transfers to you).
/// </summary>
public sealed class CardpackBurdenBearerCard : CardModel
{
    public override CardMultiplayerConstraint MultiplayerConstraint =>
        CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(5)
    ];

    public CardpackBurdenBearerCard()
        : base(
            canonicalEnergyCost: 1,
            type: CardType.Skill,
            rarity: CardRarity.Uncommon,
            targetType: TargetType.AnyAlly)
    {
    }

    protected override async Task OnPlay(
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, "cardPlay.Target");

        Player ally = cardPlay.Target.Player!;
        if (ally == Owner)
            return;

        PlayerCombatState? allyCombat = ally.PlayerCombatState;
        if (allyCombat == null)
            return;

        List<CardModel> statuses = allyCombat.AllCards
            .Where(c => c.Type == CardType.Status
                        && c.Pile is { Type: not PileType.Exhaust and not PileType.Play })
            .ToList();

        if (statuses.Count == 0)
            return;

        int max = Math.Min(DynamicVars.Cards.IntValue, statuses.Count);

        // "Up to N" — player may confirm with zero selected.
        CardSelectorPrefs prefs = new(CardSelectorPrefs.AbsorbSelectionPrompt, 0, max);

        List<CardModel> picked = (await CardSelectCmd.FromSimpleGrid(
            choiceContext,
            statuses,
            Owner,
            prefs)).ToList();

        foreach (CardModel card in picked)
        {
            await CardPileCmd.GiveToAnotherPlayer(card, Owner, PileType.Draw);
        }
    }

    protected override void OnUpgrade()
    {
        // Upgrade is a cost change (1 -> 0), handled by the engine's cost ladder.
    }
}
