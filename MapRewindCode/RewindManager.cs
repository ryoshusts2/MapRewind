using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using Godot;

namespace MapRewind;

public static class RewindManager
{
    public class SnapshotData
    {
        public string NodeName { get; set; } = string.Empty;
        public SerializableRun? RunData { get; set; }
        public string RunSeed { get; set; } = string.Empty; 
        public int ActIndex { get; set; }
        public int Col { get; set; }
        public int Row { get; set; }
    }

    public static List<SnapshotData> History = new();
    private const string SaveFilePath = "user://MapRewindHistory.json";

    public static void SaveHistoryToFile()
    {
        try
        {
            var json = JsonSerializer.Serialize(History);
            // 【修复1】明确指定 Godot.FileAccess
            using var file = Godot.FileAccess.Open(SaveFilePath, Godot.FileAccess.ModeFlags.Write);
            file.StoreString(json);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] 保存历史记录失败: {ex.Message}");
        }
    }

    public static void LoadHistoryFromFile()
    {
        try
        {
            if (Godot.FileAccess.FileExists(SaveFilePath))
            {
                using var file = Godot.FileAccess.Open(SaveFilePath, Godot.FileAccess.ModeFlags.Read);
                var json = file.GetAsText();
                var loaded = JsonSerializer.Deserialize<List<SnapshotData>>(json);
                if (loaded != null)
                {
                    History = loaded;
                    GD.Print($"[MapRewind] 成功从本地恢复 {History.Count} 个历史节点！");
                }
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] 读取历史记录失败: {ex.Message}");
        }
    }

    public static void CaptureSnapshot(AbstractRoom room, int actIndex, int col, int row)
    {
        if (RunManager.Instance == null) return;
        try
        {
            SerializableRun snapshot = RunManager.Instance.ToSave(room);
            if (snapshot != null)
            {
                // 【修复2】用开局时间戳作为唯一的局内指纹，绝对不重复
                string currentSeed = snapshot.StartTime.ToString();

                // 局内指纹锁
                if (History.Count > 0 && History[0].RunSeed != currentSeed)
                {
                    GD.Print("[MapRewind] 检测到开启了新的一局，已自动清空上一局的历史记录。");
                    History.Clear();
                }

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
                    RunSeed = currentSeed,
                    ActIndex = actIndex, 
                    Col = col, 
                    Row = row 
                });
                
                GD.Print($"[MapRewind] 成功记录节点: {nodeName} (Seed: {currentSeed})");
                SaveHistoryToFile();
            }
        }
        catch (Exception ex) { GD.PrintErr($"[MapRewind] 记录快照失败: {ex.Message}"); }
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

            RunManager.Instance?.CleanUp();
            await Task.Delay(100);

            RunState loadedState = RunState.FromSerializable(data.RunData);
            
            if (loadedState != null && RunManager.Instance != null)
            {
                await RunManager.Instance.SetUpSavedSingleplayer(loadedState, data.RunData);
                NGame.Instance.ReactionContainer.InitializeNetworking(new NetSingleplayerGameService());
                await NGame.Instance.LoadRun(loadedState, data.RunData.PreFinishedRoom);
                
                try { await SaveManager.Instance.SaveRun(null); } catch { }
            }
        }
        catch (Exception ex) { GD.PrintErr($"[MapRewind] 回溯异常: {ex.Message}\n{ex.StackTrace}"); }
        finally
        {
            if (GodotObject.IsInstanceValid(canvasLayer))
            {
                var t = tree.CreateTimer(3.0);
                if (t != null)
                {
                    t.Timeout += () =>
                    {
                        if (GodotObject.IsInstanceValid(canvasLayer)) canvasLayer.QueueFree();
                    };
                }
            }
        }
    }
}