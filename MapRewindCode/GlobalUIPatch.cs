using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using System.Linq;

namespace MapRewind;

[HarmonyPatch(typeof(NGame), "_Ready")]
public static class GlobalUIPatch
{
    private static CanvasLayer? _canvas;
    private static Control? _currentOverlay;

    [HarmonyPostfix]
    public static void Postfix(NGame __instance)
    {
        if (__instance.HasNode("MapRewindUI")) return;

        _canvas = new CanvasLayer();
        _canvas.Name = "MapRewindUI";
        __instance.AddChild(_canvas);

        var btn = new Button();
        btn.Text = "春秋蝉大人！"; 
        btn.Position = new Vector2(20, 150); 
        btn.CustomMinimumSize = new Vector2(150, 50);
        _canvas.AddChild(btn);

        btn.Pressed += ShowHistoryMap; 
    }

    private static void ShowHistoryMap()
    {
        if (RewindManager.History.Count == 0) return;

        if (_currentOverlay != null && GodotObject.IsInstanceValid(_currentOverlay))
            _currentOverlay.QueueFree();

        _currentOverlay = new ColorRect();
        ((ColorRect)_currentOverlay).Color = new Color(0, 0, 0, 0.9f);
        _currentOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _currentOverlay.MouseFilter = Control.MouseFilterEnum.Stop; 

        var panel = new PanelContainer();
        panel.SetAnchorsPreset(Control.LayoutPreset.Center);
        panel.CustomMinimumSize = new Vector2(800, 600); 
        
        var vbox = new VBoxContainer();
        panel.AddChild(vbox);

        var title = new Label();
        title.Text = "选择你要回溯的历史节点";
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(title);

        var scroll = new ScrollContainer();
        scroll.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        vbox.AddChild(scroll);

        var grid = new GridContainer();
        grid.Columns = 7; 
        scroll.AddChild(grid);

        var currentActIndex = RewindManager.History.Count > 0 ? RewindManager.History[0].ActIndex : 0;
        var actSnapshots = RewindManager.History.Where(h => h.ActIndex == currentActIndex)
            .OrderBy(h => h.Row).ThenBy(h => h.Col).ToList();

        int maxRow = actSnapshots.Count > 0 ? actSnapshots.Max(h => h.Row) : 0;
        
        for (int r = 0; r <= maxRow; r++)
        {
            for (int c = 0; c < 7; c++)
            {
                var snap = actSnapshots.FirstOrDefault(h => h.Row == r && h.Col == c);
                if (snap != null)
                {
                    var nodeBtn = new Button();
                    nodeBtn.Text = $"{r}-{c}"; 
                    nodeBtn.CustomMinimumSize = new Vector2(80, 80);
                    nodeBtn.Modulate = new Color(1, 0.8f, 0.2f); 
                    
                    var snapIndex = RewindManager.History.IndexOf(snap);
                    nodeBtn.Pressed += () => ShowConfirmDialog(snapIndex);
                    grid.AddChild(nodeBtn);
                }
                else
                {
                    var empty = new Control();
                    empty.CustomMinimumSize = new Vector2(80, 80);
                    grid.AddChild(empty);
                }
            }
        }

        _currentOverlay.AddChild(panel);

        // 关闭按钮
        var backBtn = new Button() { Text = "◀" };
        backBtn.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        backBtn.Position = new Vector2(40, -160); 
        backBtn.CustomMinimumSize = new Vector2(120, 120);
        backBtn.AddThemeFontSizeOverride("font_size", 64);
        backBtn.AddThemeColorOverride("font_color", new Color(1, 1, 1));
        
        var styleNormal = new StyleBoxFlat();
        styleNormal.BgColor = new Color(0.65f, 0.1f, 0.1f);
        styleNormal.BorderWidthBottom = 4; styleNormal.BorderWidthTop = 4; styleNormal.BorderWidthLeft = 4; styleNormal.BorderWidthRight = 4;
        styleNormal.BorderColor = new Color(0.4f, 0.05f, 0.05f);
        backBtn.AddThemeStyleboxOverride("normal", styleNormal);
        backBtn.Pressed += () => {
            if (_currentOverlay != null && GodotObject.IsInstanceValid(_currentOverlay))
            {
                _currentOverlay.QueueFree();
                _currentOverlay = null;
            }
        };
        _currentOverlay.AddChild(backBtn);

        _canvas?.AddChild(_currentOverlay);
    }

    private static void ShowConfirmDialog(int index)
    {
        // 【核心权限判断】如果当前是联机且不是房主，直接拦截
        var netService = RunManager.Instance?.NetService;
        if (netService != null && netService.Type == MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Client)
        {
            var popup = new AcceptDialog();
            popup.DialogText = "只有房主才能发动春秋蝉！";
            _currentOverlay?.AddChild(popup);
            popup.PopupCentered();
            return;
        }

        var confirmDialog = new ConfirmationDialog();
        confirmDialog.DialogText = $"确定要回到 [{RewindManager.History[index].NodeName}] 吗？";
        _currentOverlay?.AddChild(confirmDialog);
        
        confirmDialog.Confirmed += () => {
            if (_currentOverlay != null && GodotObject.IsInstanceValid(_currentOverlay))
            {
                _currentOverlay.QueueFree();
                _currentOverlay = null;
            }
            
            // 发送网络同步指令
            if (netService != null && netService.Type == MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Host)
            {
                GD.Print("[MapRewind] 房主发送回溯同步广播...");
                netService.SendMessage(new RewindNetMessage { TargetIndex = index });
            }

            // 执行房主自己的本地读档
            Callable.From(() => { _ = RewindManager.RewindTo(index); }).CallDeferred();
        };
        
        confirmDialog.Canceled += () => {
            if (GodotObject.IsInstanceValid(confirmDialog)) confirmDialog.QueueFree();
        };
        
        confirmDialog.PopupCentered();
    }
}