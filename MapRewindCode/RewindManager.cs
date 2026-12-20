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
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby; // 新增
using MegaCrit.Sts2.Core.Entities.Multiplayer;    // 新增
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
            using var file = Godot.FileAccess.Open(SaveFilePath, Godot.FileAccess.ModeFlags.Write);
            file.StoreString(json);
        }
        catch (Exception ex) { GD.PrintErr($"[MapRewind] 保存历史记录失败: {ex.Message}"); }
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
                if (loaded != null) History = loaded;
            }
        }
        catch (Exception ex) { GD.PrintErr($"[MapRewind] 读取历史记录失败: {ex.Message}"); }
    }

    public static void CaptureSnapshot(AbstractRoom room, int actIndex, int col, int row)
    {
        if (RunManager.Instance == null) return;
        try
        {
            SerializableRun snapshot = RunManager.Instance.ToSave(room);
            if (snapshot != null)
            {
                string currentSeed = snapshot.StartTime.ToString();
                if (History.Count > 0 && History[0].RunSeed != currentSeed)
                {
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

        var rm = RunManager.Instance;
        if (rm?.NetService == null) return;

        // 房主先广播
        if (rm.NetService.Type == NetGameType.Host)
        {
            GD.Print($"[MapRewind] Host broadcasting rewind index={index}");
            rm.NetService.SendMessage(new RewindNetMessage { TargetIndex = index });
        }

        await ShowPoemAndRewind(data);
    }

    public static async Task RewindToMultiplayer(int index)
    {
        if (index < 0 || index >= History.Count) return;
        var data = History[index];
        if (data.RunData == null || NGame.Instance == null) return;

        await ShowPoemAndRewind(data);
    }

    private static async Task ShowPoemAndRewind(SnapshotData data)
    {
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
            GD.Print($"[MapRewind] Rewinding to: {data.NodeName}");
            await NGame.Instance.ToSignal(tween, Tween.SignalName.Finished);
            await Task.Delay(1000);

            var rm = RunManager.Instance;
            if (rm?.NetService == null) return;

            if (rm.NetService.Type == NetGameType.Singleplayer)
            {
                await RewindSingleplayer(data, rm);
            }
            else
            {
                await RewindMultiplayer(data, rm, rm.NetService);
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MapRewind] Rewind error: {ex.Message}\n{ex.StackTrace}");
        }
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

    private static async Task RewindSingleplayer(SnapshotData data, RunManager rm)
    {
        rm.CleanUp();
        await Task.Delay(100);

        RunState loadedState = RunState.FromSerializable(data.RunData);
        if (loadedState == null) return;

        await rm.SetUpSavedSingleplayer(loadedState, data.RunData);
        await NGame.Instance.LoadRun(loadedState, data.RunData.PreFinishedRoom);

        try { await SaveManager.Instance.SaveRun(null); } catch { }
    }

    private static async Task RewindMultiplayer(SnapshotData data, RunManager rm, INetGameService netService)
    {
        GD.Print("[MapRewind] Multiplayer rewind: skipping disconnect");

        RewindState.IsRewinding = true;
        try
        {
            rm.CleanUp(graceful: true);
            // 手动释放旧 InputSynchronizer（CleanUp 不会释放它）
            try { rm.InputSynchronizer?.Dispose(); } catch { }
        }
        finally
        {
            RewindState.IsRewinding = false;
        }

        GD.Print("[MapRewind] Multiplayer cleanup done without disconnect");

        var newState = RunState.FromSerializable(data.RunData);
        if (newState == null)
        {
            GD.PrintErr("[MapRewind] Failed to deserialize state");
            return;
        }

        // 构造 LoadRunLobby，用快照里的玩家列表塞进去
        var listener = new RewindLobbyListener();
        var lobby = new LoadRunLobby(netService, listener, data.RunData);

        foreach (var player in data.RunData.Players)
        {
            lobby.Players.Add(new LoadRunLobbyPlayer
            {
                id = player.NetId,
                isModded = false,
                isReady = true
            });
        }

        await rm.SetUpSavedMultiplayer(newState, lobby);
        await NGame.Instance.LoadRun(newState, data.RunData.PreFinishedRoom);

        GD.Print("[MapRewind] Multiplayer rewind complete");
    }
}