using Godot;

/// <summary>
/// On-screen drag, live resize, and quick-close dock for VirtualMouse.
/// Rendered on its own CanvasLayer (Layer = 91) at 1:1 UI pixels so grips stay
/// crisp and thumb-sized regardless of the mouse sprite's scale factor.
/// </summary>
public partial class VirtualMouse
{
	CanvasLayer controlDockLayer;
	PanelContainer controlDockPanel;
	OverlayGestureGrip dockMoveGrip;
	OverlayGestureGrip dockResizeGrip;
	Label dockResizeLabel;
	Button dockCloseButton;
	float liveResizeScale;

	const float DockGapBelowBody = 6f;
	const float ResizeSensitivityPerPx = 0.0011f;

	void BuildControlDock()
	{
		if (controlDockLayer != null && GodotObject.IsInstanceValid(controlDockLayer))
			return;

		controlDockLayer = new CanvasLayer();
		controlDockLayer.Name = "VirtualMouseControlDock";
		controlDockLayer.Layer = 91;
		controlDockLayer.Visible = enabled;
		AddChild(controlDockLayer);

		controlDockPanel = new PanelContainer();
		controlDockPanel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
		controlDockPanel.MouseFilter = Control.MouseFilterEnum.Stop;
		var dockStyle = GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.Surface, 0.92f),
			GEmueraTheme.BorderStrong,
			GEmueraTheme.ButtonRadius,
			1,
			8,
			new Vector2(0, 2),
			4, 4, 4, 4);
		controlDockPanel.AddThemeStyleboxOverride("panel", dockStyle);
		controlDockLayer.AddChild(controlDockPanel);

		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 4);
		controlDockPanel.AddChild(row);

		// Move grip ("✥"): drag 1:1 to reposition the virtual mouse body anywhere.
		dockMoveGrip = new OverlayGestureGrip
		{
			CustomMinimumSize = new Vector2(40, 36),
			DragThresholdPx = 2f,
			MouseDefaultCursorShape = Control.CursorShape.Move,
			TooltipText = MultiLanguage.Get("Overlay.DragToMove", "Drag to move"),
		};
		dockMoveGrip.DragMoved += OnDockMoveDragged;
		row.AddChild(dockMoveGrip);

		var moveBg = CreateDockChipBackground(GEmueraTheme.Border);
		dockMoveGrip.AddChild(moveBg);
		var moveLbl = CreateDockChipLabel("✥", 16);
		moveBg.AddChild(moveLbl);

		// Resize grip ("◢"): drag right/down to grow, left/up to shrink live.
		dockResizeGrip = new OverlayGestureGrip
		{
			CustomMinimumSize = new Vector2(46, 36),
			DragThresholdPx = 0f,
			MouseDefaultCursorShape = Control.CursorShape.Fdiagsize,
			TooltipText = MultiLanguage.Get("Overlay.DragToResize", "Drag to resize"),
		};
		dockResizeGrip.DragStarted += OnDockResizeStarted;
		dockResizeGrip.DragMoved += OnDockResizeMoved;
		dockResizeGrip.DragEnded += OnDockResizeEnded;
		row.AddChild(dockResizeGrip);

		var resizeBg = CreateDockChipBackground(GEmueraTheme.WithAlpha(GEmueraTheme.Accent, 0.65f));
		dockResizeGrip.AddChild(resizeBg);
		dockResizeLabel = CreateDockChipLabel("◢", 14);
		resizeBg.AddChild(dockResizeLabel);

		// One-tap close button ("✕"): hides virtual mouse immediately.
		dockCloseButton = new Button();
		dockCloseButton.Text = "✕";
		dockCloseButton.FocusMode = Control.FocusModeEnum.None;
		dockCloseButton.CustomMinimumSize = new Vector2(36, 36);
		dockCloseButton.AddThemeFontSizeOverride("font_size", 14);
		dockCloseButton.TooltipText = MultiLanguage.Get("QuickButtons.Close", "Close");
		GEmueraTheme.ApplySystemButton(dockCloseButton);
		dockCloseButton.Pressed += OnDockClosePressed;
		row.AddChild(dockCloseButton);

		controlDockPanel.Size = controlDockPanel.GetCombinedMinimumSize();
		UpdateControlDockOpacity();
		UpdateControlDockTransform();
	}

	static PanelContainer CreateDockChipBackground(Color borderColor)
	{
		var bg = new PanelContainer();
		bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		bg.MouseFilter = Control.MouseFilterEnum.Ignore;
		bg.AddThemeStyleboxOverride("panel", GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.SurfaceRaised, 0.92f),
			borderColor,
			GEmueraTheme.SmallRadius,
			1, 0, null,
			2, 2, 2, 2));
		return bg;
	}

	static Label CreateDockChipLabel(string text, int fontSize)
	{
		var lbl = new Label();
		lbl.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		lbl.Text = text;
		lbl.HorizontalAlignment = HorizontalAlignment.Center;
		lbl.VerticalAlignment = VerticalAlignment.Center;
		lbl.MouseFilter = Control.MouseFilterEnum.Ignore;
		lbl.AddThemeFontSizeOverride("font_size", fontSize);
		lbl.AddThemeColorOverride("font_color", GEmueraTheme.TextPrimary);
		return lbl;
	}

	void OnDockMoveDragged(Vector2 delta, Vector2 _)
	{
		if (!enabled)
			return;
		MoveComponentBy(delta);
	}

	void OnDockResizeStarted()
	{
		liveResizeScale = Scale.X;
		UpdateDockResizeBadge(liveResizeScale);
	}

	void OnDockResizeMoved(Vector2 delta, Vector2 _)
	{
		if (!enabled)
			return;
		liveResizeScale = Mathf.Clamp(
			liveResizeScale + (delta.X + delta.Y) * ResizeSensitivityPerPx,
			MinScale,
			MaxScale);
		Scale = Vector2.One * liveResizeScale;
		RefreshButtonLabelLayout();
		ClampBodyToViewport();
		UpdateDockResizeBadge(liveResizeScale);
		UpdateControlDockTransform();
	}

	void OnDockResizeEnded(bool wasDrag)
	{
		if (wasDrag)
			ConfiguredScale = liveResizeScale;
		if (dockResizeLabel != null && GodotObject.IsInstanceValid(dockResizeLabel))
			dockResizeLabel.Text = "◢";
	}

	void OnDockClosePressed()
	{
		Disable();
		EmueraContent.instance?.RefreshVirtualPointerVisibility();
	}

	void UpdateDockResizeBadge(float scale)
	{
		if (dockResizeLabel != null && GodotObject.IsInstanceValid(dockResizeLabel))
			dockResizeLabel.Text = $"{Mathf.RoundToInt(scale * 100f)}%";
	}

	void RefreshControlDockVisibility()
	{
		if (controlDockLayer != null && GodotObject.IsInstanceValid(controlDockLayer))
			controlDockLayer.Visible = enabled;
		if (!enabled)
		{
			dockMoveGrip?.CancelTracking();
			dockResizeGrip?.CancelTracking();
		}
		else
		{
			UpdateControlDockTransform();
		}
	}

	void UpdateControlDockOpacity()
	{
		if (controlDockPanel != null && GodotObject.IsInstanceValid(controlDockPanel))
		{
			var c = controlDockPanel.Modulate;
			c.A = Mathf.Max(0.70f, ConfiguredOpacity);
			controlDockPanel.Modulate = c;
		}
	}

	public void RefreshSafeAreaLayout()
	{
		if (!enabled)
			return;
		ClampBodyToViewport();
	}

	void UpdateControlDockTransform()
	{
		if (controlDockPanel == null || !GodotObject.IsInstanceValid(controlDockPanel))
			return;
		var vp = GetViewport();
		if (vp == null)
			return;

		Rect2 safeRect = EmueraContent.GetSafeViewportRect(vp);
		Vector2 dockSize = controlDockPanel.GetCombinedMinimumSize();
		controlDockPanel.Size = dockSize;

		float bodyBottomY = GlobalPosition.Y + bodyBoundsLocal.End.Y * Scale.Y;
		float bodyTopY = GlobalPosition.Y + bodyBoundsLocal.Position.Y * Scale.Y;
		float desiredX = GlobalPosition.X - dockSize.X * 0.5f;
		float desiredY = bodyBottomY + DockGapBelowBody;

		// If the mouse body is near the bottom edge, flip the dock neatly above it.
		if (desiredY + dockSize.Y > safeRect.End.Y - 4f)
			desiredY = bodyTopY - dockSize.Y - DockGapBelowBody;

		controlDockPanel.Position = OverlayGestureGrip.ClampPositionToSafeRect(
			new Vector2(desiredX, desiredY),
			dockSize,
			safeRect,
			4f);
	}

	bool IsControlDockActiveOrHit(Vector2 globalPos)
	{
		if ((dockMoveGrip != null && GodotObject.IsInstanceValid(dockMoveGrip) && dockMoveGrip.IsDragging)
			|| (dockResizeGrip != null && GodotObject.IsInstanceValid(dockResizeGrip) && dockResizeGrip.IsDragging))
			return true;

		if (controlDockLayer == null || !GodotObject.IsInstanceValid(controlDockLayer) || !controlDockLayer.Visible)
			return false;
		if (controlDockPanel == null || !GodotObject.IsInstanceValid(controlDockPanel))
			return false;

		return controlDockPanel.GetGlobalRect().Grow(4f).HasPoint(globalPos);
	}
}
