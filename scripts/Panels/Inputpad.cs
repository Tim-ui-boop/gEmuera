using Godot;
using MinorShift.Emuera.GameProc;

// Mobile-first input overlay for emuera prompts. It follows virtual keyboard
// geometry instead of relying on desktop-style fixed placement.
public partial class Inputpad : Control
{
	CanvasLayer overlayLayer;
	PanelContainer panel;
	HBoxContainer hbox;
	OverlayGestureGrip dragGrip;
	OverlayGestureGrip resizeGrip;
	LineEdit inputField;
	Button confirmBtn;
	Button repeatBtn;
	Button closeBtn;
	string lastInput;
	int lastKeyboardHeight = -1;
	bool hasCustomPosition;
	Vector2 customPosition;
	float customWidth = -1f;
	const float MinBarWidth = 280f;
	// IME 高度查询节流：可见期间不必每帧调用 DisplayServer 原生查询，
	// 累积到 ~100ms 再查一次即可；布局只在数值实际变化时应用。
	const float ImePollIntervalSeconds = 0.1f;
	float imePollAccumulator;
	// Component interface: panels advertise their own show/hide state changes so
	// host scenes can react without polling. Emitted purely additively; callers
	// that never connect are unaffected.
	[Signal]
	public delegate void PadShownEventHandler();

	[Signal]
	public delegate void PadHiddenEventHandler();

	// Controls are sized for touch operation in exported APKs. Keep these values
	// coordinated with EmueraContent system-button minimums when changing UI scale.
	// Exported so the layout metrics are reusable/tunable per scene instance.
	[Export]
	public int PanelHeight = 64;
	[Export]
	public int SideMargin = 10;
	[Export]
	public int BottomMargin = 12;

	public override void _Ready()
	{
		Visible = false;
		ZIndex = 96;
		SetAnchorsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Ignore;
		SetProcess(false);

		overlayLayer = new CanvasLayer();
		overlayLayer.Layer = 96;
		overlayLayer.Visible = false;
		AddChild(overlayLayer);

		panel = new PanelContainer();
		panel.SetAnchorsPreset(LayoutPreset.TopLeft);
		panel.MouseFilter = Control.MouseFilterEnum.Stop;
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
		hbox.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		hbox.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
		hbox.AddThemeConstantOverride("separation", 6);
		panel.AddChild(hbox);

		dragGrip = OverlayGestureGrip.CreateBarDragGrip(
			widthPx: 32f,
			heightPx: 48f,
			tooltip: MultiLanguage.Get("Overlay.DragToMove", "Drag to move"));
		dragGrip.DragMoved += OnBarDragged;
		hbox.AddChild(dragGrip);

		inputField = new LineEdit();
		inputField.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		inputField.CustomMinimumSize = new Vector2(0, 48);
		inputField.AddThemeFontSizeOverride("font_size", 16);
		inputField.TextSubmitted += OnTextSubmitted;
		hbox.AddChild(inputField);

		confirmBtn = new Button();
		confirmBtn.Text = MultiLanguage.Get("Inputpad.Confirm", "OK");
		confirmBtn.CustomMinimumSize = new Vector2(64, 48);
		confirmBtn.AddThemeFontSizeOverride("font_size", 15);
		EmueraContent.StyleButton(confirmBtn);
		confirmBtn.Pressed += OnConfirm;
		hbox.AddChild(confirmBtn);

		repeatBtn = new Button();
		repeatBtn.Text = MultiLanguage.Get("Inputpad.Repeat", "Repeat");
		repeatBtn.CustomMinimumSize = new Vector2(82, 48);
		repeatBtn.AddThemeFontSizeOverride("font_size", 15);
		EmueraContent.StyleButton(repeatBtn);
		repeatBtn.Pressed += OnRepeat;
		hbox.AddChild(repeatBtn);

		closeBtn = new Button();
		closeBtn.Text = "✕";
		closeBtn.CustomMinimumSize = new Vector2(44, 48);
		closeBtn.AddThemeFontSizeOverride("font_size", 16);
		EmueraContent.StyleButton(closeBtn);
		closeBtn.Pressed += HidePad;
		hbox.AddChild(closeBtn);

		resizeGrip = OverlayGestureGrip.CreateBarResizeGrip(
			widthPx: 32f,
			heightPx: 48f,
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

	public override void _Process(double delta)
	{
		if (!Visible)
			return;
		// Android reports virtual keyboard height asynchronously after focus. Poll
		// only while visible so the panel tracks IME animation without adding idle
		// work during normal console rendering. ~100ms 节流：数值变化才应用布局，
		// 布局更新时机与未节流时一致（仅查询频率降低）。
		imePollAccumulator += (float)delta;
		if (imePollAccumulator < ImePollIntervalSeconds)
			return;
		imePollAccumulator = 0f;
		int keyboardHeight = GetVirtualKeyboardHeight();
		if (keyboardHeight != lastKeyboardHeight)
			ApplyPanelLayout();
	}

	bool isApplyingLayout;
	void ApplyPanelLayout()
	{
		// 输入栏是交互控件，必须落在系统安全区内；正文坐标仍由 EmueraContent
		// 统一映射，避免前摄/挖孔遮住确认按钮或输入框。
		if (panel == null)
			return;
		// 防重入：下面 set_Size 会触发 NotificationResized → _Notification → 本方法，
		// 不加守卫会在 _Ready 首帧直接无限递归（godot-master: NEVER set size in a
		// resize notification without a re-entrancy guard）。
		if (isApplyingLayout)
			return;
		isApplyingLayout = true;
		try
		{
			var safeRect = EmueraContent.GetSafeViewportRect(GetViewport());
			var viewportSize = safeRect.Size;
			int keyboardHeight = GetVirtualKeyboardHeight();
			lastKeyboardHeight = keyboardHeight;
			float logicalKeyboardHeight = ConvertKeyboardHeightToViewportUnits(keyboardHeight);
			Position = safeRect.Position;
			Size = viewportSize;
			float maxBarWidth = Mathf.Max(MinBarWidth, viewportSize.X - SideMargin * 2);
			float width = customWidth > 0f
				? Mathf.Clamp(customWidth, MinBarWidth, maxBarWidth)
				: maxBarWidth;
			float availableBottomY = safeRect.Position.Y + viewportSize.Y - BottomMargin - logicalKeyboardHeight - PanelHeight;
			float defaultX = safeRect.Position.X + (viewportSize.X - width) * 0.5f;
			float defaultY = Mathf.Max(safeRect.Position.Y + 8, availableBottomY);
			Vector2 pos = hasCustomPosition ? customPosition : new Vector2(defaultX, defaultY);
			var imeSafeRect = new Rect2(
				safeRect.Position,
				new Vector2(safeRect.Size.X, Mathf.Max(PanelHeight + 16f, safeRect.Size.Y - logicalKeyboardHeight)));
			pos = OverlayGestureGrip.ClampPositionToSafeRect(pos, new Vector2(width, PanelHeight), imeSafeRect, 4f);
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

	static int GetVirtualKeyboardHeight()
	{
		// Desktop/editor returns zero to preserve the existing testing workflow.
		// Android values can briefly be negative or stale, so clamp at the boundary.
		if (!OS.HasFeature("mobile"))
			return 0;
		return System.Math.Max(0, DisplayServer.VirtualKeyboardGetHeight());
	}

	float ConvertKeyboardHeightToViewportUnits(int rawPhysicalKeyboardHeight)
	{
		if (rawPhysicalKeyboardHeight <= 0)
			return 0f;
		var viewport = GetViewport();
		var windowSize = DisplayServer.WindowGetSize();
		if (viewport == null || windowSize.Y <= 0)
			return rawPhysicalKeyboardHeight;
		float visibleHeight = viewport.GetVisibleRect().Size.Y;
		if (visibleHeight <= 0)
			return rawPhysicalKeyboardHeight;
		return rawPhysicalKeyboardHeight * (visibleHeight / windowSize.Y);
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
		if (confirmBtn != null)
			confirmBtn.Text = MultiLanguage.Get("Inputpad.Confirm", "OK");
		if (repeatBtn != null)
			repeatBtn.Text = MultiLanguage.Get("Inputpad.Repeat", "Repeat");
		if (dragGrip != null)
			dragGrip.TooltipText = MultiLanguage.Get("Overlay.DragToMove", "Drag to move");
		if (resizeGrip != null)
			resizeGrip.TooltipText = MultiLanguage.Get("Overlay.DragToResize", "Drag to resize");
	}

	internal void UpdateInputType(InputType type)
	{
		// Godot 4 LineEdit does not expose VirtualKeyboardType in this version.
		// Mobile keyboard type switching is skipped.
		var console = MinorShift.Emuera.GlobalStatic.Console;
		if (console != null && console.IsWaitingOnePhrase)
		{
			inputField.MaxLength = 1;
		}
		else
		{
			inputField.MaxLength = 0;
		}
	}

	void OnTextSubmitted(string text)
	{
		lastInput = text;
		EmueraThread.instance.Input(text, true);
		inputField.Text = "";
	}

	void OnConfirm()
	{
		if (inputField.Visible)
		{
			lastInput = inputField.Text;
			EmueraThread.instance.Input(lastInput, true);
		}
		else
		{
			EmueraThread.instance.Input("", true);
		}
		inputField.Text = "";
	}

	void OnRepeat()
	{
		if (string.IsNullOrEmpty(lastInput))
			return;

		if (inputField.Visible)
		{
			inputField.Text = lastInput;
			inputField.CaretColumn = inputField.Text.Length;
		}
		else
		{
			EmueraThread.instance.Input(lastInput, true);
		}
	}

	public void ShowPad()
	{
		ApplyPanelLayout();
		Visible = true;
		if (overlayLayer != null)
			overlayLayer.Visible = true;
		SetProcess(true);
		GetParent()?.MoveChild(this, GetParent().GetChildCount() - 1);
		inputField.Text = "";
		inputField.GrabFocus();
		EmitSignal(SignalName.PadShown);
	}

	public void HidePad()
	{
		Visible = false;
		if (overlayLayer != null)
			overlayLayer.Visible = false;
		SetProcess(false);
		lastKeyboardHeight = -1;
		inputField.Text = "";
		inputField.ReleaseFocus();
		EmitSignal(SignalName.PadHidden);
	}

	public bool IsShow => Visible;

	public void RefreshSafeAreaLayout()
	{
		ApplyPanelLayout();
	}

	public bool HasInputFocus()
	{
		return inputField != null && inputField.HasFocus();
	}

	public void ApplyFont(Font font, int fontSize)
	{
		if (inputField == null || confirmBtn == null || repeatBtn == null)
			return;
		int uiFontSize = Mathf.Clamp(fontSize, 14, 17);
		if (font != null)
		{
			inputField.AddThemeFontOverride("font", font);
			confirmBtn.AddThemeFontOverride("font", font);
			repeatBtn.AddThemeFontOverride("font", font);
		}
		inputField.AddThemeFontSizeOverride("font_size", uiFontSize);
		confirmBtn.AddThemeFontSizeOverride("font_size", Mathf.Clamp(uiFontSize - 1, 14, 16));
		repeatBtn.AddThemeFontSizeOverride("font_size", Mathf.Clamp(uiFontSize - 1, 14, 16));
	}
}
