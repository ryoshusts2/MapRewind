using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Multiplayer;
using Godot;

namespace MapRewind;

public static class RewindManager
{
    public class SnapshotData
    {
        public string NodeName = string.Empty;
        public SerializableRun? RunData;
        public SerializableRoom? RoomData;
        public int ActIndex;
        public int Col;
        public int Row;
    }

    public static List<SnapshotData> History = new();

    public static void CaptureSnapshot(AbstractRoom room, int actIndex, int col, int row)
    {
        if (RunManager.Instance == null) return;
        try
        {
            SerializableRun snapshot = RunManager.Instance.ToSave(room);
            if (snapshot != null)
            {
                string nodeName = $"第 {actIndex + 1} 层 - 坐标({col}, {row})";
                if (History.Count > 0)
                {
                    var last = History[^1];
                    if (last.Col == col && last.Row == row && last.ActIndex == actIndex) return;
                }

                History.Add(new SnapshotData
                {
                    NodeName = nodeName,
                    RunData = snapshot,
                    RoomData = snapshot.PreFinishedRoom,
                    ActIndex = actIndex,
                    Col = col,
                    Row = row
                });
                GD.Print($"[MapRewind] 成功记录节点: {nodeName}");
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] 记录快照失败: {ex.Message}");
        }
    }

    public static async Task RewindTo(int index)
    {
        if (index < 0 || index >= History.Count) return;
        var data = History[index];
        if (data.RunData == null || NGame.Instance == null) return;

        // UI 遮罩
        var canvasLayer = new CanvasLayer();
        var overlay = new ColorRect();
        overlay.Color = new Color(0.05f, 0.02f, 0.02f, 1.0f); 
        overlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        overlay.MouseFilter = Control.MouseFilterEnum.Stop;
        canvasLayer.AddChild(overlay);

        var centerContainer = new CenterContainer();
        centerContainer.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        overlay.AddChild(centerContainer);

        var vbox = new VBoxContainer();
        vbox.Alignment = BoxContainer.AlignmentMode.Center;
        centerContainer.AddChild(vbox);

        string[] poems = {
            "落魄谷中寒风吹，春秋蝉鸣少年归。",
            "荡魂山处石人泪，定仙游走魔向北。",
            "逆流河上万仙退，爱情不敌坚持泪。",
            "宿命天成命中败，仙尊悔而我不悔。"
        };

        var labels = new List<Label>();
        foreach (var line in poems)
        {
            var label = new Label();
            label.Text = line;
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.AddThemeFontSizeOverride("font_size", 64); 
            label.AddThemeColorOverride("font_color", new Color(0.85f, 0.8f, 0.75f));
            label.Modulate = new Color(1, 1, 1, 0); 
            vbox.AddChild(label);
            labels.Add(label);
        }
        
        var tree = Engine.GetMainLoop() as SceneTree;
        if (tree == null) return;
        tree.Root.AddChild(canvasLayer);

        var tween = NGame.Instance.CreateTween();
        for (int i = 0; i < labels.Count; i++)
        {
            tween.TweenProperty(labels[i], "modulate:a", 1.0f, 0.8f).SetDelay(0.6f); 
        }

        try
        {
            GD.Print($"[MapRewind] 准备回溯到: {data.NodeName}");
            await NGame.Instance.ToSignal(tween, Tween.SignalName.Finished);
            await Task.Delay(1000); 

            GD.Print("[MapRewind] 正在执行【防随机数错位】完美读档...");
            
            // 复刻主菜单读档流程
            RunManager.Instance?.CleanUp();
            await Task.Delay(100);

            RunState loadedState = RunState.FromSerializable(data.RunData);
            
            if (loadedState != null && RunManager.Instance != null)
            {
                await RunManager.Instance.SetUpSavedSingleplayer(loadedState, data.RunData);
                
                // 【核心修复】为了防错位，我们手动接管 LoadRun 的内部流程
                NGame.Instance.ReactionContainer.InitializeNetworking(new NetSingleplayerGameService());
                
                // 预加载资源
                await PreloadManager.LoadRunAssets(loadedState.Players.Select(p => p.Character));
                await PreloadManager.LoadActAssets(loadedState.Act);
                
                // 【关键】记住当前的 RNG 状态
                var originalRngState = loadedState.Rng.ToSerializable();
                
                // 启动跑团并生成主场景
                RunManager.Instance.Launch();
                NGame.Instance.RootSceneContainer.SetCurrentScene(NRun.Create(loadedState));
                
                // 强行生成地图（这一步必定会消耗 RNG）
                await RunManager.Instance.GenerateMap();
                
                // 【绝杀】把 RNG 状态强行倒回生成地图前！
                loadedState.Rng.LoadFromSerializable(originalRngState);
                
                // 最后再加载房间数据，确保事件和过去一模一样
                await RunManager.Instance.LoadIntoLatestMapCoord(AbstractRoom.FromSerializable(data.RoomData, loadedState));
                
                GD.Print($"[MapRewind] 成功回溯到: {data.NodeName}");
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] 回溯异常: {ex.Message}\n{ex.StackTrace}");
        }
        finally
        {
            if (GodotObject.IsInstanceValid(canvasLayer) && tree != null)
            {
                var timer = tree.CreateTimer(3.0);
                if (timer != null)
                {
                    timer.Timeout += () => 
                    {
                        if (GodotObject.IsInstanceValid(canvasLayer))
                        {
                            canvasLayer.QueueFree();
                        }
                    };
                }
            }
        }
    }
}