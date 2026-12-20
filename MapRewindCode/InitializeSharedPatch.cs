using System;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using Godot;

namespace MapRewind;

[HarmonyPatch(typeof(RunManager), "InitializeShared")]
public static class InitializeSharedPatch
{
    [HarmonyPostfix]
    public static void Postfix(RunManager __instance)
    {
        try
        {
            var netService = __instance.NetService;
            if (netService == null) return;
            if (netService.Type == NetGameType.Singleplayer) return;

            try { netService.UnregisterMessageHandler<RewindNetMessage>(OnRewindReceived); } catch { }
            netService.RegisterMessageHandler<RewindNetMessage>(OnRewindReceived);
            GD.Print($"[MapRewind] Registered rewind handler on {netService.Type}");
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] Failed to register handler: {ex.Message}");
        }
    }

    private static void OnRewindReceived(RewindNetMessage msg, ulong senderId)
    {
        try
        {
            GD.Print($"[MapRewind] Received rewind message index={msg.TargetIndex} from {senderId}");
            var rm = RunManager.Instance;
            if (rm?.NetService == null) return;
            if (rm.NetService.Type != NetGameType.Client) return; // host 自己本地执行
            _ = RewindManager.RewindToMultiplayer(msg.TargetIndex);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] Rewind handler error: {ex.Message}");
        }
    }
}