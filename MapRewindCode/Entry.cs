using System;
using System.Reflection;
using HarmonyLib;
using Godot;
using MegaCrit.Sts2.Core.Runs;           // 引入 RunManager
using MegaCrit.Sts2.Core.Multiplayer.Game; // 引入网络相关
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
            GD.Print("[MapRewind] Harmony patches applied.");
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] Harmony patch failed: {ex.Message}\n{ex.StackTrace}");
        }

        // ================= 核心：注册网络消息 =================
        try
        {
            var netService = RunManager.Instance?.NetService;
            // 如果当前有网络服务，就注册监听器
            if (netService != null)
            {
                // 注册自定义网络包
                netService.RegisterMessageHandler<RewindNetMessage>(OnReceiveRewindMessage);
                GD.Print("[MapRewind] 成功注册网络消息接收器！");
            }
            else
            {
                GD.Print("[MapRewind] 尚未初始化网络服务，跳过注册。");
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] 网络消息注册失败: {ex.Message}");
        }

        // 加载本地的历史记录文件
        RewindManager.LoadHistoryFromFile();
        GD.Print("[MapRewind] initialized.");
    }

    // 客机收到房主消息后执行的回调
    private static void OnReceiveRewindMessage(RewindNetMessage message, ulong senderId)
    {
        GD.Print($"[MapRewind] 收到来自房主({senderId})的回溯指令，目标索引: {message.TargetIndex}");
        
        // 客机直接调用同样的本地回溯逻辑
        _ = RewindManager.RewindTo(message.TargetIndex);
    }
}