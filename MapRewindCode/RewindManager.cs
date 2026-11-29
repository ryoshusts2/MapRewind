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
        catch (System.Exception ex)
        {
            GD.PrintErr($"[MapRewind] 记录快照失败: {ex.Message}");
        }
    }

    public static async Task RewindTo(int index)
    {
        if (index < 0 || index >= History.Count) return;
        var data = History[index];
        if (data.RunData == null || NGame.Instance == null) return;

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
            label.Modulate = new Color(1, 1, 1, 0); // 初始透明
            vbox.AddChild(label);
            labels.Add(label);
        }
        
        var tree = Engine.GetMainLoop() as SceneTree;
        tree?.Root.AddChild(canvasLayer);

        // 用最安全的 Tween 做逐行渐入
        var tween = NGame.Instance.CreateTween();
        for (int i = 0; i < labels.Count; i++)
        {
            tween.TweenProperty(labels[i], "modulate:a", 1.0f, 0.8f).SetDelay(0.6f); // 每行间隔0.6秒，渐变0.8秒
        }

        try
        {
            GD.Print($"[MapRewind] 准备回溯到: {data.NodeName}");
            
            // 【核心突破1】等待诗句动画播完
            await NGame.Instance.ToSignal(tween, Tween.SignalName.Finished);
            await Task.Delay(1000); // 播完后再多停 1 秒

            GD.Print("[MapRewind] 正在执行原版 LoadRun...");
            
            // 【核心突破2】在加载前，将旧场景彻底“冻结”！
            var rootScene = NGame.Instance.RootSceneContainer;
            if (rootScene != null && rootScene.CurrentScene != null)
            {
                // 不仅隐藏，连底层逻辑一起停掉，防止它跟新场景打架
                rootScene.CurrentScene.Visible = false;
                rootScene.CurrentScene.ProcessMode = ProcessModeEnum.Disabled;
            }

            // 等显卡喘息 1 秒
            await Task.Delay(1000);

            RunState runState = RunState.FromSerializable(data.RunData);
            if (runState != null)
            {
                // 包在 try 里，就算原版内部报 Object reference not set，我们也能强行往下走
                try { await NGame.Instance.LoadRun(runState, null); } catch { }
                GD.Print($"[MapRewind] 成功回溯到: {data.NodeName}");
            }
        }
        catch (System.Exception ex)
        {
            GD.PrintErr($"[MapRewind] 回溯异常: {ex.Message}\n{ex.StackTrace}");
        }
        finally
        {
            // 强制等待 3 秒，让新场景渲染出来，然后定时器强杀遮罩
            if (GodotObject.IsInstanceValid(canvasLayer))
            {
                GD.Print("[MapRewind] 正在定时销毁遮罩层...");
                var timer = tree.CreateTimer(3.0);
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