using System.Threading.Tasks;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;

namespace Sts2CustomCards.Testing;

/// <summary>
/// Dev console command: cardtest. Runs the card self-test in the current session.
/// </summary>
public sealed class CardTestConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "cardtest";

    public override string Args => "";

    public override string Description =>
        "Runs the StS2 Custom Cards self-test (2-player test run + scripted card plays).";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        Task task = CardSelfTest.RunAsync();
        return new CmdResult(task, success: true, "Card self-test started -> " + CardSelfTest.ResultsPath);
    }
}
