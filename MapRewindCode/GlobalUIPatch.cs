using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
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

        // 【新增】监听手机的“返回键/返回手势”
        _currentOverlay.GuiInput += (InputEvent @event) =>
        {
            if (@event.IsActionPressed("ui_cancel")) // ui_cancel 是 Godot 默认的返回键映射
            {
                CloseOverlay();
                _currentOverlay.AcceptEvent(); // 拦截事件，防止穿透到原版游戏
            }
        };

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

        var btnClose = new Button() { Text = "取消并关闭地图 (或按返回键)" };
        btnClose.Pressed += CloseOverlay;
        vbox.AddChild(btnClose);

        _currentOverlay.AddChild(panel);
        _canvas?.AddChild(_currentOverlay);
    }

    private static void ShowConfirmDialog(int index)
    {
        var confirmDialog = new ConfirmationDialog();
        confirmDialog.DialogText = $"确定要回到 [{RewindManager.History[index].NodeName}] 吗？";
        _currentOverlay?.AddChild(confirmDialog);
        
        confirmDialog.Confirmed += () => {
            if (GodotObject.IsInstanceValid(_currentOverlay)) {
                _currentOverlay.QueueFree();
                _currentOverlay = null;
            }
            Callable.From(() => { _ = RewindManager.RewindTo(index); }).CallDeferred();
        };
        
        confirmDialog.Canceled += () => {
            if (GodotObject.IsInstanceValid(confirmDialog)) confirmDialog.QueueFree();
        };
        
        confirmDialog.PopupCentered();
    }

    // 【新增】统一处理关闭界面的逻辑
    private static void CloseOverlay()
    {
        if (_currentOverlay != null && GodotObject.IsInstanceValid(_currentOverlay))
        {
            _currentOverlay.QueueFree();
            _currentOverlay = null;
        }
    }
}