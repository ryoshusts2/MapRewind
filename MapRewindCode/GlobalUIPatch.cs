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

        // ================= 核心修改：绘制原版左下角的返回键 =================
        var backBtn = new Button() { Text = "◀" };
        backBtn.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        backBtn.Position = new Vector2(40, -160); // 放在左下角偏上的位置
        backBtn.CustomMinimumSize = new Vector2(120, 120);
        
        // 字体大小和颜色
        backBtn.AddThemeFontSizeOverride("font_size", 64);
        backBtn.AddThemeColorOverride("font_color", new Color(1, 1, 1));
        
        // 模拟原版的红色底图样式
        var styleNormal = new StyleBoxFlat();
        styleNormal.BgColor = new Color(0.65f, 0.1f, 0.1f);
        styleNormal.BorderWidthBottom = 4;
        styleNormal.BorderWidthTop = 4;
        styleNormal.BorderWidthLeft = 4;
        styleNormal.BorderWidthRight = 4;
        styleNormal.BorderColor = new Color(0.4f, 0.05f, 0.05f);
        
        var styleHover = new StyleBoxFlat();
        styleHover.BgColor = new Color(0.8f, 0.2f, 0.2f);
        styleHover.BorderWidthBottom = 4;
        styleHover.BorderWidthTop = 4;
        styleHover.BorderWidthLeft = 4;
        styleHover.BorderWidthRight = 4;
        styleHover.BorderColor = new Color(0.5f, 0.1f, 0.1f);

        backBtn.AddThemeStyleboxOverride("normal", styleNormal);
        backBtn.AddThemeStyleboxOverride("hover", styleHover);
        backBtn.AddThemeStyleboxOverride("pressed", styleHover);

        backBtn.Pressed += () => {
            if (_currentOverlay != null && GodotObject.IsInstanceValid(_currentOverlay))
            {
                _currentOverlay.QueueFree();
                _currentOverlay = null;
            }
        };
        _currentOverlay.AddChild(backBtn);
        // ================= 核心修改：绘制原版左下角的返回键 =================
        var backBtn = new Button() { Text = "◀" };
        backBtn.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        backBtn.Position = new Vector2(40, -160); // 放在左下角偏上的位置
        backBtn.CustomMinimumSize = new Vector2(120, 120);
        
        // 字体大小和颜色
        backBtn.AddThemeFontSizeOverride("font_size", 64);
        backBtn.AddThemeColorOverride("font_color", new Color(1, 1, 1));
        
        // 模拟原版的红色底图样式
        var styleNormal = new StyleBoxFlat();
        styleNormal.BgColor = new Color(0.65f, 0.1f, 0.1f);
        styleNormal.BorderWidthBottom = 4;
        styleNormal.BorderWidthTop = 4;
        styleNormal.BorderWidthLeft = 4;
        styleNormal.BorderWidthRight = 4;
        styleNormal.BorderColor = new Color(0.4f, 0.05f, 0.05f);
        
        var styleHover = new StyleBoxFlat();
        styleHover.BgColor = new Color(0.8f, 0.2f, 0.2f);
        styleHover.BorderWidthBottom = 4;
        styleHover.BorderWidthTop = 4;
        styleHover.BorderWidthLeft = 4;
        styleHover.BorderWidthRight = 4;
        styleHover.BorderColor = new Color(0.5f, 0.1f, 0.1f);

        backBtn.AddThemeStyleboxOverride("normal", styleNormal);
        backBtn.AddThemeStyleboxOverride("hover", styleHover);
        backBtn.AddThemeStyleboxOverride("pressed", styleHover);

        backBtn.Pressed += () => {
            if (_currentOverlay != null && GodotObject.IsInstanceValid(_currentOverlay))
            {
                _currentOverlay.QueueFree();
                _currentOverlay = null;
            }
        };
        _currentOverlay.AddChild(backBtn);
        // ====================================================================

        _canvas?.AddChild(_currentOverlay);
    }

    private static void ShowConfirmDialog(int index)
    {
        var confirmDialog = new ConfirmationDialog();
        confirmDialog.DialogText = $"确定要回到 [{RewindManager.History[index].NodeName}] 吗？";
        _currentOverlay?.AddChild(confirmDialog);
        
        confirmDialog.Confirmed += () => {
            if (_currentOverlay != null && GodotObject.IsInstanceValid(_currentOverlay))
            {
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
}