using Godot;

public partial class Scalepad : Control
{
    CanvasLayer overlayLayer;
    PanelContainer panel;
    HBoxContainer hbox;
    HSlider slider;
    Label valueLabel;
    Button fitBtn;
    Button closeBtn;

    // Component interface: panels advertise their own show/hide state changes so
    // host scenes can react without polling. Emitted purely additively; callers
    // that never connect are unaffected.
    [Signal]
    public delegate void PadShownEventHandler();

    [Signal]
    public delegate void PadHiddenEventHandler();

    // Exported so the layout metrics are reusable/tunable per scene instance.
    [Export]
    public int PanelHeight = 58;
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
        panel.AddChild(hbox);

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
            var width = Mathf.Max(1, viewportSize.X - SideMargin * 2);
            panel.Position = new Vector2(
                safeRect.Position.X + SideMargin,
                Mathf.Max(safeRect.Position.Y + 8, safeRect.Position.Y + viewportSize.Y - BottomMargin - PanelHeight));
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

    // Re-read cached MultiLanguage texts after a language change. Idempotent.
    public void RefreshUiTexts()
    {
        if (fitBtn != null)
            fitBtn.Text = MultiLanguage.Get("Scalepad.AutoFit", "Fit");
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
