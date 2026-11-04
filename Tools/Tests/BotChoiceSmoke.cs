using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using Runtime.DI;
using Runtime.Game.Card;
using Runtime.Shared;
using UnityEngine;
using VContainer;

public static class BotChoiceSmoke
{
    public static string Run()
    {
        if (!Application.isPlaying) throw new Exception("Run during a host game with bots.");
        var scope = UnityEngine.Object.FindFirstObjectByType<GameLifetimeScope>();
        var session = scope.Container.Resolve<NetworkSession>();
        var state = scope.Container.Resolve<Phase4CardStateService>();
        int botId = session.PlayerInfos.First(player => player.IsBot).PlayerId;
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var request = typeof(Phase4CardStateService).GetMethod("RequestChoiceAsync", flags);
        var pending = (IDictionary)typeof(Phase4CardStateService).GetField("_pendingChoices", flags).GetValue(state);
        int before = pending.Count;
        foreach (Phase4ChoicePrompt prompt in Enum.GetValues(typeof(Phase4ChoicePrompt)))
        {
            var choice = (UniTask<int>)request.Invoke(state, new object[] { botId, prompt, 0 });
            if (choice.Status != UniTaskStatus.Succeeded) throw new Exception("Bot waited for human UI: " + prompt);
            int value = choice.GetAwaiter().GetResult();
            if (value < 0 || value > 1 || pending.Count != before) throw new Exception("Invalid or leaked bot choice: " + prompt);
        }
        return "PASS: bot answers dilemma, odd/even and direction prompts without human UI or leftover pending choices.";
    }
}
