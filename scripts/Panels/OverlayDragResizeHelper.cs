using Godot;
using System;

/// <summary>
/// Reusable touch + mouse drag/resize grip control for in-game floating overlays.
///
/// Design properties:
/// - Zero idle overhead: _Input is disabled until a press begins on this control.
/// - 1:1 finger tracking: converts touch positions to viewport/canvas coordinates so
///   moving the parent panel never cancels out the drag delta (no half-speed jitter).
/// - Fast-swipe safe: once pressed, tracks the exact finger/mouse button across the
///   whole viewport via _Input so fast drags never slip off small corner grips.
/// - Android emulate_mouse_from_touch safe: suppresses synthetic mouse events arriving
///   shortly after touch input so a single tap/drag never double-fires.
/// </summary>
public partial class OverlayGestureGrip : Control
{
	public float DragThresholdPx { get; set; } = 8f;
	public bool HighlightOnDrag { get; set; } = true;

	public event Action DragStarted;
	public event Action<Vector2, Vector2> DragMoved;
	public event Action<bool> DragEnded;
	public event Action Tapped;

	bool tracking;
	bool trackingIsTouch;
	int trackingPointerIndex = -1;
	bool dragCrossedThreshold;
	Vector2 startCanvasPos;
	Vector2 lastCanvasPos;
	ulong lastTouchMsec;

	const ulong MouseSuppressAfterTouchMs = 300;

	public bool IsDragging => tracking && dragCrossedThreshold;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Stop;
		SetProcessInput(false);
	}

	public override void _ExitTree()
	{
		CancelTracking();
	}

	public void CancelTracking()
	{
		if (!tracking)
			return;
		tracking = false;
		dragCrossedThreshold = false;
		trackingPointerIndex = -1;
		SetProcessInput(false);
		if (HighlightOnDrag)
			Modulate = Colors.White;
	}

	public override void _GuiInput(InputEvent @event)
	{
		if (tracking)
			return;

		if (@event is InputEventScreenTouch touch)
		{
			lastTouchMsec = Time.GetTicksMsec();
			if (!touch.Pressed)
				return;
			Vector2 canvasPos = GetGlobalTransform() * touch.Position;
			BeginTracking(isTouch: true, pointerIndex: touch.Index, canvasPos: canvasPos);
			AcceptInput();
			return;
		}

		if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
		{
			if (IsSuppressedSyntheticMouse())
				return;
			BeginTracking(isTouch: false, pointerIndex: -1, canvasPos: mb.GlobalPosition);
			AcceptInput();
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (!tracking)
		{
			SetProcessInput(false);
			return;
		}

		if (trackingIsTouch)
		{
			if (@event is InputEventScreenDrag drag && drag.Index == trackingPointerIndex)
			{
				lastTouchMsec = Time.GetTicksMsec();
				HandleMove(drag.Position);
				AcceptInput();
				return;
			}
			if (@event is InputEventScreenTouch touch && touch.Index == trackingPointerIndex && !touch.Pressed)
			{
				lastTouchMsec = Time.GetTicksMsec();
				HandleRelease();
				AcceptInput();
				return;
			}
			return;
		}

		if (@event is InputEventMouseMotion motion)
		{
			HandleMove(motion.GlobalPosition);
			AcceptInput();
			return;
		}
		if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
		{
			HandleRelease();
			AcceptInput();
		}
	}

	bool IsSuppressedSyntheticMouse()
	{
		return lastTouchMsec > 0 && Time.GetTicksMsec() - lastTouchMsec < MouseSuppressAfterTouchMs;
	}

	void BeginTracking(bool isTouch, int pointerIndex, Vector2 canvasPos)
	{
		tracking = true;
		trackingIsTouch = isTouch;
		trackingPointerIndex = pointerIndex;
		dragCrossedThreshold = DragThresholdPx <= 0.1f;
		startCanvasPos = canvasPos;
		lastCanvasPos = canvasPos;
		SetProcessInput(true);
		if (HighlightOnDrag)
			Modulate = new Color(1.22f, 1.24f, 1.35f, 1f);
		if (dragCrossedThreshold)
			DragStarted?.Invoke();
	}

	void HandleMove(Vector2 canvasPos)
	{
		if (!dragCrossedThreshold)
		{
			if (canvasPos.DistanceTo(startCanvasPos) < DragThresholdPx)
				return;
			dragCrossedThreshold = true;
			DragStarted?.Invoke();
			Vector2 initialDelta = canvasPos - lastCanvasPos;
			lastCanvasPos = canvasPos;
			if (initialDelta.LengthSquared() > 0.0001f)
				DragMoved?.Invoke(initialDelta, canvasPos);
			return;
		}

		Vector2 delta = canvasPos - lastCanvasPos;
		lastCanvasPos = canvasPos;
		if (delta.LengthSquared() > 0.0001f)
			DragMoved?.Invoke(delta, canvasPos);
	}

	void HandleRelease()
	{
		bool wasDrag = dragCrossedThreshold;
		tracking = false;
		dragCrossedThreshold = false;
		trackingPointerIndex = -1;
		SetProcessInput(false);
		if (HighlightOnDrag)
			Modulate = Colors.White;

		DragEnded?.Invoke(wasDrag);
		if (!wasDrag)
			Tapped?.Invoke();
	}

	void AcceptInput()
	{
		var vp = GetViewport();
		if (vp != null && GodotObject.IsInstanceValid(vp))
			vp.SetInputAsHandled();
	}

	/// <summary>Creates a subtle touch-friendly corner resize grip control ("◢" or "◣").</summary>
	public static OverlayGestureGrip CreateCornerResizeGrip(
		bool bottomLeft = false,
		float sizePx = 36f,
		string tooltip = "Drag to resize")
	{
		var grip = new OverlayGestureGrip
		{
			CustomMinimumSize = new Vector2(sizePx, sizePx),
			Size = new Vector2(sizePx, sizePx),
			DragThresholdPx = 0f,
			TooltipText = tooltip,
			MouseDefaultCursorShape = bottomLeft ? CursorShape.Bdiagsize : CursorShape.Fdiagsize,
		};

		var bg = new PanelContainer();
		bg.SetAnchorsPreset(LayoutPreset.FullRect);
		bg.MouseFilter = MouseFilterEnum.Ignore;
		var style = GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.SurfaceRaised, 0.85f),
			GEmueraTheme.WithAlpha(GEmueraTheme.Accent, 0.55f),
			GEmueraTheme.SmallRadius,
			1,
			0,
			null,
			0, 0, 0, 0);
		bg.AddThemeStyleboxOverride("panel", style);
		grip.AddChild(bg);

		var label = new Label();
		label.SetAnchorsPreset(LayoutPreset.FullRect);
		label.Text = bottomLeft ? "◣" : "◢";
		label.HorizontalAlignment = HorizontalAlignment.Center;
		label.VerticalAlignment = VerticalAlignment.Center;
		label.MouseFilter = MouseFilterEnum.Ignore;
		label.AddThemeFontSizeOverride("font_size", 15);
		label.AddThemeColorOverride("font_color", GEmueraTheme.TextSecondary);
		grip.AddChild(label);

		return grip;
	}

	/// <summary>Creates a slim vertical drag handle pill ("⋮⋮") for horizontal toolbars.</summary>
	public static OverlayGestureGrip CreateBarDragGrip(
		float widthPx = 34f,
		float heightPx = 44f,
		string tooltip = "Drag to move")
	{
		var grip = new OverlayGestureGrip
		{
			CustomMinimumSize = new Vector2(widthPx, heightPx),
			DragThresholdPx = 4f,
			TooltipText = tooltip,
			MouseDefaultCursorShape = CursorShape.Move,
		};

		var bg = new PanelContainer();
		bg.SetAnchorsPreset(LayoutPreset.FullRect);
		bg.MouseFilter = MouseFilterEnum.Ignore;
		var style = GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.Surface, 0.90f),
			GEmueraTheme.BorderStrong,
			GEmueraTheme.SmallRadius,
			1,
			0,
			null,
			0, 0, 0, 0);
		bg.AddThemeStyleboxOverride("panel", style);
		grip.AddChild(bg);

		var label = new Label();
		label.SetAnchorsPreset(LayoutPreset.FullRect);
		label.Text = "⋮⋮";
		label.HorizontalAlignment = HorizontalAlignment.Center;
		label.VerticalAlignment = VerticalAlignment.Center;
		label.MouseFilter = MouseFilterEnum.Ignore;
		label.AddThemeFontSizeOverride("font_size", 14);
		label.AddThemeColorOverride("font_color", GEmueraTheme.TextSecondary);
		grip.AddChild(label);

		return grip;
	}

	/// <summary>Creates a slim horizontal resize grip ("↔") for horizontal toolbars.</summary>
	public static OverlayGestureGrip CreateBarResizeGrip(
		float widthPx = 34f,
		float heightPx = 44f,
		string tooltip = "Drag to resize width")
	{
		var grip = new OverlayGestureGrip
		{
			CustomMinimumSize = new Vector2(widthPx, heightPx),
			DragThresholdPx = 0f,
			TooltipText = tooltip,
			MouseDefaultCursorShape = CursorShape.Hsize,
		};

		var bg = new PanelContainer();
		bg.SetAnchorsPreset(LayoutPreset.FullRect);
		bg.MouseFilter = MouseFilterEnum.Ignore;
		var style = GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.Surface, 0.90f),
			GEmueraTheme.WithAlpha(GEmueraTheme.Accent, 0.55f),
			GEmueraTheme.SmallRadius,
			1,
			0,
			null,
			0, 0, 0, 0);
		bg.AddThemeStyleboxOverride("panel", style);
		grip.AddChild(bg);

		var label = new Label();
		label.SetAnchorsPreset(LayoutPreset.FullRect);
		label.Text = "↔";
		label.HorizontalAlignment = HorizontalAlignment.Center;
		label.VerticalAlignment = VerticalAlignment.Center;
		label.MouseFilter = MouseFilterEnum.Ignore;
		label.AddThemeFontSizeOverride("font_size", 15);
		label.AddThemeColorOverride("font_color", GEmueraTheme.TextSecondary);
		grip.AddChild(label);

		return grip;
	}

	/// <summary>Clamps a top-left panel position so the entire panel stays inside safeRect.</summary>
	public static Vector2 ClampPositionToSafeRect(Vector2 pos, Vector2 panelSize, Rect2 safeRect, float padding = 4f)
	{
		float minX = safeRect.Position.X + padding;
		float minY = safeRect.Position.Y + padding;
		float maxX = Mathf.Max(minX, safeRect.Position.X + safeRect.Size.X - panelSize.X - padding);
		float maxY = Mathf.Max(minY, safeRect.Position.Y + safeRect.Size.Y - panelSize.Y - padding);
		return new Vector2(
			Mathf.Clamp(pos.X, minX, maxX),
			Mathf.Clamp(pos.Y, minY, maxY));
	}
}
