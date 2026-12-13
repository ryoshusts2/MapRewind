using System;
using System.Reflection;
using HarmonyLib;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib;
using STS2RitsuLib.Interop.AutoRegistration;

namespace MapRewind;

public static class Entry
{
    public const string ModId = "MapRewind";
    public static readonly string ResPath = $"res://{ModId}";

    public static void Init()
    {
        var assembly = Assembly.GetExecutingAssembly();
        GD.Print("[MapRewind] Initializing...");

        try
        {
            RitsuLibFramework.EnsureGodotScriptsRegistered(assembly, null);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] EnsureGodotScriptsRegistered failed: {ex.Message}");
        }

        try
        {
            var harmony = new Harmony(ModId);
            harmony.PatchAll(assembly);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] Harmony patch failed: {ex.Message}\n{ex.StackTrace}");
        }

        // 挂载网络包接收器（如果当前是联机环境）
        try
        {
            var netService = RunManager.Instance?.NetService;
            if (netService != null && netService.Type != NetGameType.Singleplayer)
            {
                netService.RegisterMessageHandler<RewindNetMessage>(OnReceiveRewindMessage);
                GD.Print("[MapRewind] 成功注册网络回溯消息接收器！");
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] 网络包注册失败: {ex.Message}");
        }

        RewindManager.LoadHistoryFromFile();
        GD.Print("[MapRewind] initialized.");
    }

    // 客机收到房主指令后的处理
    private static void OnReceiveRewindMessage(RewindNetMessage message, ulong senderId)
    {
        GD.Print($"[MapRewind] 收到来自房主的回溯指令，目标索引: {message.TargetIndex}");
        // 执行客机的本地读档
        _ = RewindManager.RewindTo(message.TargetIndex);
    }
}