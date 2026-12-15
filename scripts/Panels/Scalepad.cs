using Godot;

public partial class Scalepad : Control
{
    CanvasLayer overlayLayer;
    PanelContainer panel;
    HBoxContainer hbox;
    OverlayGestureGrip dragGrip;
    OverlayGestureGrip resizeGrip;
    HSlider slider;
    Label valueLabel;
    Button fitBtn;
    Button closeBtn;
    bool hasCustomPosition;
    Vector2 customPosition;
    float customWidth = -1f;
    const float MinBarWidth = 310f;

    // Component interface: panels advertise their own show/hide state changes so
    // host scenes can react without polling. Emitted purely additively; callers
    // that never connect are unaffected.
    [Signal]
    public delegate void PadShownEventHandler();

    [Signal]
    public delegate void PadHiddenEventHandler();

    // Exported so the layout metrics are reusable/tunable per scene instance.
    [Export]
    public int PanelHeight = 106;
    [Export]
    public int SideMargin = 10;
    [Export]
    public int BottomMargin = 12;

    public override void _Ready()
    {
        Visible = false;
        ZIndex = 95;
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        overlayLayer = new CanvasLayer();
        overlayLayer.Layer = 95;
        overlayLayer.Visible = false;
        AddChild(overlayLayer);

        panel = new PanelContainer();
        panel.SetAnchorsPreset(LayoutPreset.TopLeft);
        panel.MouseFilter = MouseFilterEnum.Stop;
        overlayLayer.AddChild(panel);

        var style = GEmueraTheme.SurfaceStyle(
            GEmueraTheme.WithAlpha(GEmueraTheme.SurfaceRaised, 0.94f),
            GEmueraTheme.Border,
            GEmueraTheme.CardRadius,
            1,
            8,
            new Vector2(0, 4),
            8, 8, 7, 7);
        panel.AddThemeStyleboxOverride("panel", style);

        hbox = new HBoxContainer();
        hbox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        hbox.SizeFlagsVertical = SizeFlags.ExpandFill;
        hbox.AddThemeConstantOverride("separation", 6);
        var rows = new VBoxContainer();
        panel.AddChild(rows);
        rows.AddChild(hbox);
        var presets = new MenuButton { Text = MultiLanguage.Get("Scalepad.Presets", "Scale defaults…") };
        rows.AddChild(presets);
        var menu = presets.GetPopup();
        menu.AddItem(MultiLanguage.Get("Scalepad.All", "Save current scale for all games"), 0);
        menu.AddItem(MultiLanguage.Get("Scalepad.This", "Save current scale for this game"), 1);
        menu.AddItem(MultiLanguage.Get("Scalepad.Inherit", "Reset this game to default"), 2);
        menu.AddItem(MultiLanguage.Get("Scalepad.ResetGlobal", "Reset all-games default"), 3);
        menu.IdPressed += id => EmueraContent.instance?.ChangeScaleDefault(id);

        dragGrip = OverlayGestureGrip.CreateBarDragGrip(
            widthPx: 32f,
            heightPx: 44f,
            tooltip: MultiLanguage.Get("Overlay.DragToMove", "Drag to move"));
        dragGrip.DragMoved += OnBarDragged;
        hbox.AddChild(dragGrip);

        var oneBtn = new Button();
        oneBtn.Text = "1:1";
        oneBtn.CustomMinimumSize = new Vector2(60, 44);
        oneBtn.AddThemeFontSizeOverride("font_size", 15);
        EmueraContent.StyleButton(oneBtn);
        oneBtn.Pressed += () => SetScale(1.0f);
        hbox.AddChild(oneBtn);

        fitBtn = new Button();
        fitBtn.Text = MultiLanguage.Get("Scalepad.AutoFit", "Fit");
        fitBtn.CustomMinimumSize = new Vector2(60, 44);
        fitBtn.AddThemeFontSizeOverride("font_size", 15);
        EmueraContent.StyleButton(fitBtn);
        fitBtn.Pressed += OnAutoFit;
        hbox.AddChild(fitBtn);

        slider = new HSlider();
        slider.MinValue = 0.35;
        slider.MaxValue = 3.0;
        slider.Step = 0.05;
        slider.Value = 1.0;
        slider.CustomMinimumSize = new Vector2(0, 44);
        slider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        slider.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        slider.ValueChanged += OnSliderChanged;
        hbox.AddChild(slider);

        valueLabel = new Label();
        valueLabel.Text = "100%";
        valueLabel.CustomMinimumSize = new Vector2(56, 44);
        valueLabel.AddThemeFontSizeOverride("font_size", 15);
        valueLabel.VerticalAlignment = VerticalAlignment.Center;
        valueLabel.HorizontalAlignment = HorizontalAlignment.Right;
        hbox.AddChild(valueLabel);

        closeBtn = new Button();
        closeBtn.Text = "✕";
        closeBtn.CustomMinimumSize = new Vector2(44, 44);
        closeBtn.AddThemeFontSizeOverride("font_size", 15);
        EmueraContent.StyleButton(closeBtn);
        closeBtn.Pressed += HidePad;
        hbox.AddChild(closeBtn);

        resizeGrip = OverlayGestureGrip.CreateBarResizeGrip(
            widthPx: 32f,
            heightPx: 44f,
            tooltip: MultiLanguage.Get("Overlay.DragToResize", "Drag to resize"));
        resizeGrip.DragMoved += OnBarResized;
        hbox.AddChild(resizeGrip);

        ApplyPanelLayout();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            ApplyPanelLayout();
    }

    bool isApplyingLayout;
    void ApplyPanelLayout()
    {
        if (panel == null)
            return;
        // 防重入：set_Size 触发 NotificationResized → _Notification → 本方法，需守卫防无限递归。
        if (isApplyingLayout)
            return;
        isApplyingLayout = true;
        try
        {
            var safeRect = EmueraContent.GetSafeViewportRect(GetViewport());
            var viewportSize = safeRect.Size;
            Position = safeRect.Position;
            Size = viewportSize;
            float maxBarWidth = Mathf.Max(MinBarWidth, viewportSize.X - SideMargin * 2);
            float width = customWidth > 0f
                ? Mathf.Clamp(customWidth, MinBarWidth, maxBarWidth)
                : maxBarWidth;
            float defaultX = safeRect.Position.X + (viewportSize.X - width) * 0.5f;
            float defaultY = Mathf.Max(safeRect.Position.Y + 8, safeRect.Position.Y + viewportSize.Y - BottomMargin - PanelHeight);
            Vector2 pos = hasCustomPosition ? customPosition : new Vector2(defaultX, defaultY);
            pos = OverlayGestureGrip.ClampPositionToSafeRect(pos, new Vector2(width, PanelHeight), safeRect, 4f);
            if (hasCustomPosition)
                customPosition = pos;
            panel.Position = pos;
            panel.CustomMinimumSize = new Vector2(0, PanelHeight);
            panel.Size = new Vector2(width, PanelHeight);
        }
        finally
        {
            isApplyingLayout = false;
        }
    }

    void OnSliderChanged(double value)
    {
        SetScale((float)value);
    }

    void OnAutoFit()
    {
        int safeWidth = EmueraContent.ContentSafeWidth > 0
            ? EmueraContent.ContentSafeWidth
            : DisplayServer.WindowGetSize().X;
        float visualWidth = EmueraContent.instance?.GetCurrentVisualContentWidth() ?? 0.0f;
        float drawableWidth = MinorShift.Emuera.Config.DrawableWidth + 3;
        // eraFL 右侧信息窗等相对 div 可能伸出配置宽度，Fit 应按真实可视宽度缩放。
        float fitWidth = Mathf.Max(drawableWidth, visualWidth);
        float scale;
        if (fitWidth > 0)
            // Fit 目标是实际渲染缩放填满安全区：contentScale × uiScaleCompensation =
            // safeWidth / fitWidth，contentScale 是用户值语义，故补偿因子要除回去。
            scale = safeWidth / fitWidth / EmueraContent.UiScaleCompensation;
        else
            scale = 1.0f;
        if (scale < 0.35f) scale = 0.35f;
        if (scale > 3.0f) scale = 3.0f;
        SetScale(scale);
    }

    public void SetScale(float scale)
    {
        SyncScale(scale);
        EmueraContent.instance?.SetContentScale(scale);
    }

    public void SyncScale(float scale)
    {
        if (slider != null)
        {
            slider.SetBlockSignals(true);
            slider.Value = scale;
            slider.SetBlockSignals(false);
        }
        if (valueLabel != null)
            valueLabel.Text = string.Format("{0}%", Mathf.RoundToInt(scale * 100f));
    }

    void OnBarDragged(Vector2 delta, Vector2 _)
    {
        if (panel == null)
            return;
        if (!hasCustomPosition)
        {
            customPosition = panel.Position;
            hasCustomPosition = true;
        }
        customPosition += delta;
        ApplyPanelLayout();
    }

    void OnBarResized(Vector2 delta, Vector2 _)
    {
        if (panel == null)
            return;
        var safeRect = EmueraContent.GetSafeViewportRect(GetViewport());
        float maxBarWidth = Mathf.Max(MinBarWidth, safeRect.Size.X - SideMargin * 2);
        float currentW = customWidth > 0f ? customWidth : panel.Size.X;
        customWidth = Mathf.Clamp(currentW + delta.X, MinBarWidth, maxBarWidth);
        ApplyPanelLayout();
    }

    // Re-read cached MultiLanguage texts after a language change. Idempotent.
    public void RefreshUiTexts()
    {
        if (fitBtn != null)
            fitBtn.Text = MultiLanguage.Get("Scalepad.AutoFit", "Fit");
        if (dragGrip != null)
            dragGrip.TooltipText = MultiLanguage.Get("Overlay.DragToMove", "Drag to move");
        if (resizeGrip != null)
            resizeGrip.TooltipText = MultiLanguage.Get("Overlay.DragToResize", "Drag to resize");
    }

    public void ShowPad()
    {
        ApplyPanelLayout();
        Visible = true;
        if (overlayLayer != null)
            overlayLayer.Visible = true;
        GetParent()?.MoveChild(this, GetParent().GetChildCount() - 1);
        EmitSignal(SignalName.PadShown);
    }

    public void HidePad()
    {
        Visible = false;
        if (overlayLayer != null)
            overlayLayer.Visible = false;
        EmitSignal(SignalName.PadHidden);
    }

    public void ApplyFont(Font font, int fontSize)
    {
        if (hbox == null)
            return;
        int uiFontSize = Mathf.Clamp(fontSize, 14, 16);
        foreach (var c in hbox.GetChildren())
        {
            if (c is Control ctrl)
            {
                if (font != null)
                    ctrl.AddThemeFontOverride("font", font);
                ctrl.AddThemeFontSizeOverride("font_size", uiFontSize);
            }
        }
    }

    public bool IsShow => Visible;

    public void RefreshSafeAreaLayout()
    {
        ApplyPanelLayout();
    }
}
