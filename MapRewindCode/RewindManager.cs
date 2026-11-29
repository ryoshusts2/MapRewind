using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Nodes;
using Godot;

namespace MapRewind;

public static class RewindManager
{
    public class SnapshotData
    {
        public string NodeName = string.Empty;
        public SerializableRun? RunData;
        public int ActIndex;
        public int Col;
        public int Row;
    }

    public static List<SnapshotData> History = new();

    public static void CaptureSnapshot(int actIndex, int col, int row)
    {
        if (RunManager.Instance == null) return;
        try
        {
            SerializableRun snapshot = RunManager.Instance.ToSave(null);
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

        // 1. 创建全屏黑底和绝对居中的诗句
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

            GD.Print("[MapRewind] 【物理切场版】正在执行！");
            
            RunState runState = RunState.FromSerializable(data.RunData);
            if (runState != null && NGame.Instance.RootSceneContainer != null)
            {
                // 1. 启动新局
                RunManager.Instance.Launch();

                // 2. 生成新的游戏主节点并替换场景（此时旧场景会被丢弃到回收站）
                var newRunNode = NRun.Create(runState);
                if (newRunNode != null)
                {
                    NGame.Instance.RootSceneContainer.SetCurrentScene(newRunNode);
                }

                // 3. 【核心突破】给底层两帧的时间，让 Godot 把旧场景的僵尸代码彻底扫进垃圾堆！
                await NGame.Instance.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                await NGame.Instance.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

                // 4. 此时旧场景已死透，再安全地生成新地图
                GD.Print("[MapRewind] 旧场景已清理，正在生成新地图...");
                await RunManager.Instance.GenerateMap();
                try { await RunManager.Instance.LoadIntoLatestMapCoord(null); } catch { }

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
                GD.Print("[MapRewind] 正在定时销毁遮罩层...");
                var timer = tree.CreateTimer(3.0);
                if (timer != null)
                {
                    timer.Timeout += () => 
                    {
                        if (GodotObject.IsInstanceValid(canvasLayer))
                        {
                            canvasLayer.QueueFree();
                            GD.Print("[MapRewind] 遮罩层已销毁，画面恢复！");
                        }
                    };
                }
            }
        }
    }
}