using Godot;
using System.Collections.Generic;

public partial class OptionWindow : Control
{
	CanvasLayer overlayLayer;
	ColorRect backdropScrim;
	PanelContainer popupPanel;
	OverlayGestureGrip headerDragGrip;
	Label headerTitleLabel;
	Button headerResetButton;
	Button headerCloseButton;
	OverlayGestureGrip cornerResizeGrip;
	bool hasCustomPosition;
	Vector2 customPosition;
	bool hasCustomSize;
	Vector2 customSize;
	const float MinPopupWidth = 300f;
	const float MinPopupHeight = 260f;
	// 系统级 UI 缩放（root.ContentScaleFactor）：启动器与游戏内面板整体放大缩小，
	// 不影响游戏画面内容（其缩放独立走 Scalepad/双指捏合）。
	Slider uiScaleSlider;
	Label uiScaleValue;
	// 字体大小（XEmuera 排版级缩放）：驱动核心字号 Config.FontSize 运行时重设，
	// 行高/PRINTC 分栏按比例重算、文字按新字号重渲染（锐利）；图片不随字号缩放。
	// 与缩放板（内容层矩阵缩放，含图片）是两条独立机制。
	Slider fontSizeSlider;
	Label fontSizeLabel;
	Label fontLabel;
	// 方向控制（仅 Android 构建时创建）：跟随手机朝向 / 手动旋转。
	CheckButton followOrientationToggle;
	Button rotateScreenButton;
	Label followOrientationLabel;
	Label rotateScreenLabel;
	Slider quickButtonWidthSlider;
	Label quickButtonWidthLabel;
	Slider quickFontSizeSlider;
	Label quickFontSizeLabel;
	Slider buttonDragSensitivitySlider;
	Label buttonDragSensitivityLabel;
	Slider virtualCursorSensitivitySlider;
	Label virtualCursorSensitivityValue;
	Slider virtualMouseScaleSlider;
	Label virtualMouseScaleValue;
	Slider virtualMouseOpacitySlider;
	Label virtualMouseOpacityValue;
	CheckButton pinchZoomToggle;
	CheckButton quickFlipToggle;
	CheckButton quickFloatingToggle;
	CheckButton vsyncToggle;
	CheckButton lockLandscapeToggle;
	CheckButton mobileLayoutLoggingToggle;
	CheckButton mobileLayoutPanelToggle;
	Label mobileLayoutGroupTitle;
	Label mobileLayoutLoggingLabel;
	Label mobileLayoutPanelLabel;
	Label mobileLayoutHintLabel;
	Slider maxVisibleLinesSlider;
	Label maxVisibleLinesLabel;
	// 游戏界面左右额外留白（仅移动端生效）：全面屏/曲面屏安全区显示异常时手动修正。
	Slider gameViewLeftPaddingSlider;
	Label gameViewLeftPaddingValue;
	Slider gameViewRightPaddingSlider;
	Label gameViewRightPaddingValue;
	OptionButton resolutionOption;
	OptionButton languageOption;
	OptionButton frameRateOption;

	// MultiLanguage-driven description labels (values are slider-derived numbers
	// and stay untouched); refreshed together when the language changes.
	Label uiScaleLabel;
	Label quickWidthLabel;
	Label quickFontLabel;
	Label sensitivityLabel;
	Label virtualCursorSensitivityLabel;
	Label virtualMouseScaleLabel;
	Label virtualMouseOpacityLabel;
	Label pinchZoomLabel;
	Label quickFlipLabel;
	Label quickFloatingLabel;
	Label maxLinesTextLabel;
	Label gameViewLeftPaddingLabel;
	Label gameViewRightPaddingLabel;
	Label gameViewPaddingHintLabel;
	Label resLabel;
	Label fpsLabel;
	Label vsyncLabel;
	Label vsyncHintLabel;
	Label lockLandscapeLabel;
	Label langLabel;
	Button closeBtn;

	// Group section titles (Display / Quick / Input / System), also
	// MultiLanguage-driven and refreshed by ApplyLanguageTexts.
	Label displayGroupTitle;
	Label quickGroupTitle;
	Label inputGroupTitle;
	Label systemGroupTitle;

	static readonly string[] languages = new string[] { "default", "zh_cn", "en_us", "jp" };
	static readonly string[] languageNames = new string[] { "Default", "简体中文", "English", "日本語" };

	// Component interface: the popup advertises its open/close state so host
	// scenes can react without polling. Emitted purely additively; callers that
	// never connect are unaffected.
	[Signal]
	public delegate void PopupOpenedEventHandler();

	[Signal]
	public delegate void PopupClosedEventHandler();

	// Exported so the dialog size is reusable/tunable per scene instance.
	[Export]
	public Vector2I PopupSize = new Vector2I(520, 640);

	public override void _Ready()
	{
		overlayLayer = new CanvasLayer();
		overlayLayer.Layer = 115;
		overlayLayer.Visible = false;
		AddChild(overlayLayer);

		backdropScrim = new ColorRect();
		backdropScrim.SetAnchorsPreset(LayoutPreset.FullRect);
		backdropScrim.Color = new Color(0.03f, 0.04f, 0.07f, 0.42f);
		backdropScrim.MouseFilter = MouseFilterEnum.Stop;
		backdropScrim.GuiInput += OnBackdropGuiInput;
		overlayLayer.AddChild(backdropScrim);

		popupPanel = new PanelContainer();
		popupPanel.SetAnchorsPreset(LayoutPreset.TopLeft);
		popupPanel.MouseFilter = MouseFilterEnum.Stop;
		popupPanel.ClipContents = true;
		popupPanel.Size = new Vector2(PopupSize.X, PopupSize.Y);
		var panelStyle = GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.Surface, 0.97f),
			GEmueraTheme.BorderStrong,
			GEmueraTheme.CardRadius + 2,
			1,
			16,
			new Vector2(0, 6),
			0, 0, 0, 0);
		popupPanel.AddThemeStyleboxOverride("panel", panelStyle);
		overlayLayer.AddChild(popupPanel);

		var overlayRoot = new Control();
		overlayRoot.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		overlayRoot.SizeFlagsVertical = SizeFlags.ExpandFill;
		overlayRoot.MouseFilter = MouseFilterEnum.Pass;
		popupPanel.AddChild(overlayRoot);

		var margin = new MarginContainer();
		margin.SetAnchorsPreset(LayoutPreset.FullRect);
		margin.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		margin.SizeFlagsVertical = SizeFlags.ExpandFill;
		SetMargins(margin, 14);
		overlayRoot.AddChild(margin);

		var rootVBox = new VBoxContainer();
		rootVBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		rootVBox.SizeFlagsVertical = SizeFlags.ExpandFill;
		rootVBox.AddThemeConstantOverride("separation", 10);
		margin.AddChild(rootVBox);

		// Draggable header bar: move Settings anywhere on screen, reset, or close.
		var headerRow = new HBoxContainer();
		headerRow.CustomMinimumSize = new Vector2(0, 38);
		headerRow.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		headerRow.AddThemeConstantOverride("separation", 6);
		rootVBox.AddChild(headerRow);

		headerDragGrip = new OverlayGestureGrip
		{
			DragThresholdPx = 4f,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(100, 38),
			MouseDefaultCursorShape = CursorShape.Move,
			TooltipText = MultiLanguage.Get("Overlay.DragToMove", "Drag to move"),
		};
		headerDragGrip.DragMoved += OnPopupDragged;
		headerRow.AddChild(headerDragGrip);

		var dragBarBg = new PanelContainer();
		dragBarBg.SetAnchorsPreset(LayoutPreset.FullRect);
		dragBarBg.MouseFilter = MouseFilterEnum.Ignore;
		dragBarBg.AddThemeStyleboxOverride("panel", GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.SurfaceRaised, 0.80f),
			GEmueraTheme.Border,
			GEmueraTheme.SmallRadius,
			1, 0, null,
			10, 10, 4, 4));
		headerDragGrip.AddChild(dragBarBg);

		headerTitleLabel = new Label();
		headerTitleLabel.Text = "⋮⋮  " + MultiLanguage.Get("EmueraContent.Options", "Settings");
		headerTitleLabel.VerticalAlignment = VerticalAlignment.Center;
		headerTitleLabel.ClipText = true;
		headerTitleLabel.MouseFilter = MouseFilterEnum.Ignore;
		headerTitleLabel.AddThemeFontSizeOverride("font_size", 15);
		headerTitleLabel.AddThemeColorOverride("font_color", GEmueraTheme.TextPrimary);
		dragBarBg.AddChild(headerTitleLabel);

		headerResetButton = new Button();
		headerResetButton.Text = "↺";
		headerResetButton.FocusMode = FocusModeEnum.None;
		headerResetButton.CustomMinimumSize = new Vector2(38, 38);
		headerResetButton.AddThemeFontSizeOverride("font_size", 15);
		headerResetButton.TooltipText = MultiLanguage.Get("Overlay.ResetLayout", "Reset position & size");
		GEmueraTheme.ApplySystemButton(headerResetButton);
		headerResetButton.Pressed += ResetPopupLayout;
		headerRow.AddChild(headerResetButton);

		headerCloseButton = new Button();
		headerCloseButton.Text = "✕";
		headerCloseButton.FocusMode = FocusModeEnum.None;
		headerCloseButton.CustomMinimumSize = new Vector2(38, 38);
		headerCloseButton.AddThemeFontSizeOverride("font_size", 14);
		headerCloseButton.TooltipText = MultiLanguage.Get("QuickButtons.Close", "Close");
		GEmueraTheme.ApplySystemButton(headerCloseButton);
		headerCloseButton.Pressed += HidePopup;
		headerRow.AddChild(headerCloseButton);

		// Bottom-right corner resize grip anchored above the card corner.
		cornerResizeGrip = OverlayGestureGrip.CreateCornerResizeGrip(
			bottomLeft: false,
			sizePx: 36f,
			tooltip: MultiLanguage.Get("Overlay.DragToResize", "Drag to resize"));
		cornerResizeGrip.AnchorLeft = 1f;
		cornerResizeGrip.AnchorTop = 1f;
		cornerResizeGrip.AnchorRight = 1f;
		cornerResizeGrip.AnchorBottom = 1f;
		cornerResizeGrip.OffsetLeft = -36f;
		cornerResizeGrip.OffsetTop = -36f;
		cornerResizeGrip.OffsetRight = 0f;
		cornerResizeGrip.OffsetBottom = 0f;
		cornerResizeGrip.DragMoved += OnPopupResized;
		overlayRoot.AddChild(cornerResizeGrip);

		// Scrollable settings body: the grouped rows scroll on small screens /
		// large fonts, while the Close footer stays pinned at the bottom.
		var scroll = new ScrollContainer();
		scroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
		scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
		var sectionPicker = new OptionButton { CustomMinimumSize = new Vector2(0, 44), FitToLongestItem = false };
		var searchBar = new VBoxContainer();
		var settingsSearch = new LineEdit { ClearButtonEnabled = true, CustomMinimumSize = new Vector2(0,44) };
		searchBar.AddChild(settingsSearch);
		searchBar.AddChild(sectionPicker);
		rootVBox.AddChild(searchBar);
		rootVBox.AddChild(scroll);

		var content = new VBoxContainer();
		content.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		content.AddThemeConstantOverride("separation", 16); // 组间距
		scroll.AddChild(content);

		// ---- Display: 界面缩放 / 字体大小 / 最大行数 / 分辨率 / 帧率 ----
		var displayGroup = CreateGroup(content, out displayGroupTitle);

		var uiScaleRow = CreateRow(displayGroup, out uiScaleLabel);
		uiScaleSlider = new HSlider();
		uiScaleSlider.MinValue = UiScaleHelper.MinScale;
		uiScaleSlider.MaxValue = UiScaleHelper.MaxScale;
		uiScaleSlider.Step = 0.05;
		uiScaleSlider.Value = UiScaleHelper.current;
		uiScaleSlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		uiScaleSlider.CustomMinimumSize = new Vector2(120, 44);
		uiScaleSlider.TooltipText = MultiLanguage.Get("OptionWindow.UiScaleHint",
			"调整界面整体大小，不影响游戏画面。");
		uiScaleSlider.ValueChanged += OnUiScaleChanged;
		uiScaleSlider.DragEnded += OnUiScaleDragEnded;
		uiScaleRow.AddChild(uiScaleSlider);
		uiScaleValue = CreateValueLabel();
		uiScaleValue.Text = FormatUiScalePercent(UiScaleHelper.current);
		uiScaleRow.AddChild(uiScaleValue);

		// 字体大小：排版级缩放（XEmuera 语义）——改核心字号，行高/PRINTC 分栏按比例
		// 重算、文字重渲染；仅新输出行生效（旧行几何已固化），图片不缩放。
		// 与界面缩放（内容层矩阵，含图片）互相独立。
		var fontRow = CreateRow(displayGroup, out fontLabel);
		fontSizeSlider = new HSlider();
		fontSizeSlider.MinValue = EmueraContent.FontSizeRequestMin;
		fontSizeSlider.MaxValue = EmueraContent.FontSizeRequestMax;
		fontSizeSlider.Step = 1;
		fontSizeSlider.Value = EmueraContent.instance != null
			? EmueraContent.instance.ConsoleFontSize
			: (MinorShift.Emuera.Config.FontSize > 0 ? MinorShift.Emuera.Config.FontSize : 18);
		fontSizeSlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		fontSizeSlider.CustomMinimumSize = new Vector2(120, 44);
		fontSizeSlider.Editable = true;
		fontSizeSlider.TooltipText = MultiLanguage.Get("OptionWindow.FontSizeHint",
			"调整文字排版字号：文字按新字号重新渲染（清晰不糊），行高与 PRINTC 分栏按比例重算；仅对之后输出的行生效，图片不缩放。整体画面缩放（含图片）请用缩放板。");
		fontSizeSlider.ValueChanged += OnFontSizeChanged;
		fontRow.AddChild(fontSizeSlider);
		fontSizeLabel = CreateValueLabel();
		fontSizeLabel.Text = ((int)fontSizeSlider.Value).ToString();
		fontRow.AddChild(fontSizeLabel);

		// 方向控制：跟随手机朝向（fullSensor 忽略系统方向锁定）+ 手动旋转。
		// 全平台都创建（便于在桌面确认功能存在）；非 Android 置为不可用并说明原因。
		bool rotationAvailable = OS.GetName() == "Android";
		var followRow = CreateRow(displayGroup, out followOrientationLabel);
		followOrientationToggle = new CheckButton();
		followOrientationToggle.ButtonPressed = AndroidWindowOrientationController.FollowDeviceOrientation;
		followOrientationToggle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		followOrientationToggle.CustomMinimumSize = new Vector2(0, 44);
		followOrientationToggle.Disabled = !rotationAvailable;
		followOrientationToggle.TooltipText = rotationAvailable
			? MultiLanguage.Get("OptionWindow.FollowOrientationHint",
				"开启后即使系统开启了方向锁定，转动手机也会旋转整个界面。")
			: MultiLanguage.Get("OptionWindow.RotationAndroidOnly", "仅在 Android 设备上可用。");
		followOrientationToggle.Toggled += OnFollowOrientationToggled;
		followRow.AddChild(followOrientationToggle);

		var rotateRow = CreateRow(displayGroup, out rotateScreenLabel);
		rotateScreenButton = new Button();
		rotateScreenButton.Text = MultiLanguage.Get("OptionWindow.RotateScreen", "旋转屏幕");
		rotateScreenButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		rotateScreenButton.CustomMinimumSize = new Vector2(0, 44);
		rotateScreenButton.Disabled = !rotationAvailable;
		rotateScreenButton.TooltipText = rotationAvailable
			? MultiLanguage.Get("OptionWindow.RotateScreenHint",
				"手动把整个界面旋转 90°（会关闭「自动旋转」，改为固定方向）。")
			: MultiLanguage.Get("OptionWindow.RotationAndroidOnly", "仅在 Android 设备上可用。");
		GEmueraTheme.ApplyButton(rotateScreenButton, GEmueraTheme.Surface, GEmueraTheme.Border);
		rotateScreenButton.Pressed += OnRotateScreenPressed;
		rotateRow.AddChild(rotateScreenButton);

		// 提示：本组两条缩放相关滑条是独立机制，不要合并——
		//   界面缩放 = UiScaleHelper（root.ContentScaleFactor，只缩系统 UI）
		//   字体大小 = RequestFontSize（XEmuera 排版级缩放，重算字号/行高/PRINTC，图片不变）
		// 另有缩放板（菜单「缩放」图标 → Scalepad，SetContentScale）= 内容层矩阵缩放（含图片）。

		var maxLinesRow = CreateRow(displayGroup, out maxLinesTextLabel);
		maxVisibleLinesSlider = new HSlider();
		maxVisibleLinesSlider.MinValue = EmueraContent.MinMaxVisibleLines;
		maxVisibleLinesSlider.MaxValue = EmueraContent.MaxMaxVisibleLines;
		maxVisibleLinesSlider.Step = 20;
		maxVisibleLinesSlider.Value = EmueraContent.ConfiguredMaxVisibleLines;
		maxVisibleLinesSlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		maxVisibleLinesSlider.CustomMinimumSize = new Vector2(120, 44);
		maxVisibleLinesSlider.ValueChanged += OnMaxVisibleLinesChanged;
		maxLinesRow.AddChild(maxVisibleLinesSlider);
		maxVisibleLinesLabel = CreateValueLabel();
		maxVisibleLinesLabel.Text = ((int)maxVisibleLinesSlider.Value).ToString();
		maxLinesRow.AddChild(maxVisibleLinesLabel);

		// 全面屏/曲面屏安全区左右留白微调（仅移动端生效；桌面端禁用并显示说明）。
		// 背景：部分设备 DisplayServer 报告的左侧安全区在视觉上不可用/被曲面裁切，
		// 导致内容左侧留白异常；允许用户以像素为单位微调，立即重排游戏内容区。
		bool paddingAdjustAvailable = OS.HasFeature("mobile");
		string paddingHint = MultiLanguage.Get(
			"OptionWindow.GameViewPaddingHint",
			"Mobile only: positive values add padding and negative values remove it; use when the safe-area padding on full-screen or curved-edge phones displays incorrectly.");

		var leftPaddingRow = CreateRow(displayGroup, out gameViewLeftPaddingLabel);
		gameViewLeftPaddingSlider = new HSlider();
		gameViewLeftPaddingSlider.MinValue = EmueraContent.MinGameViewHorizontalPadding;
		gameViewLeftPaddingSlider.MaxValue = EmueraContent.MaxGameViewHorizontalPadding;
		gameViewLeftPaddingSlider.Step = 2;
		gameViewLeftPaddingSlider.Value = EmueraContent.GameViewLeftPadding;
		gameViewLeftPaddingSlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		gameViewLeftPaddingSlider.CustomMinimumSize = new Vector2(120, 44);
		gameViewLeftPaddingSlider.Editable = paddingAdjustAvailable;
		gameViewLeftPaddingSlider.TooltipText = paddingHint;
		gameViewLeftPaddingSlider.ValueChanged += OnGameViewLeftPaddingChanged;
		leftPaddingRow.AddChild(gameViewLeftPaddingSlider);
		gameViewLeftPaddingValue = CreateValueLabel();
		gameViewLeftPaddingValue.Text = FormatGameViewPadding(EmueraContent.GameViewLeftPadding);
		gameViewLeftPaddingValue.TooltipText = paddingHint;
		leftPaddingRow.AddChild(gameViewLeftPaddingValue);
		gameViewLeftPaddingLabel.TooltipText = paddingHint;

		var rightPaddingRow = CreateRow(displayGroup, out gameViewRightPaddingLabel);
		gameViewRightPaddingSlider = new HSlider();
		gameViewRightPaddingSlider.MinValue = EmueraContent.MinGameViewHorizontalPadding;
		gameViewRightPaddingSlider.MaxValue = EmueraContent.MaxGameViewHorizontalPadding;
		gameViewRightPaddingSlider.Step = 2;
		gameViewRightPaddingSlider.Value = EmueraContent.GameViewRightPadding;
		gameViewRightPaddingSlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		gameViewRightPaddingSlider.CustomMinimumSize = new Vector2(120, 44);
		gameViewRightPaddingSlider.Editable = paddingAdjustAvailable;
		gameViewRightPaddingSlider.TooltipText = paddingHint;
		gameViewRightPaddingSlider.ValueChanged += OnGameViewRightPaddingChanged;
		rightPaddingRow.AddChild(gameViewRightPaddingSlider);
		gameViewRightPaddingValue = CreateValueLabel();
		gameViewRightPaddingValue.Text = FormatGameViewPadding(EmueraContent.GameViewRightPadding);
		gameViewRightPaddingValue.TooltipText = paddingHint;
		rightPaddingRow.AddChild(gameViewRightPaddingValue);
		gameViewRightPaddingLabel.TooltipText = paddingHint;

		gameViewPaddingHintLabel = new Label();
		gameViewPaddingHintLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		gameViewPaddingHintLabel.AddThemeFontSizeOverride("font_size", 12);
		gameViewPaddingHintLabel.AddThemeColorOverride("font_color", GEmueraTheme.TextDim);
		gameViewPaddingHintLabel.Text = paddingHint;
		displayGroup.AddChild(gameViewPaddingHintLabel);

		var resRow = CreateRow(displayGroup, out resLabel);
		resolutionOption = new OptionButton();
		ResolutionHelper.RefreshResolutions();
		for (int i = 0; i < ResolutionHelper.resolutions.Count; i++)
		{
			resolutionOption.AddItem(ResolutionHelper.resolutions[i] + "p", i);
		}
		if (ResolutionHelper.resolution_index >= 0 && ResolutionHelper.resolution_index < ResolutionHelper.resolutions.Count)
			resolutionOption.Select(ResolutionHelper.resolution_index);
		resolutionOption.ItemSelected += OnResolutionSelected;
		resolutionOption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		resRow.AddChild(resolutionOption);
		// Resolution is a no-op on Android (ResolutionHelper.Apply returns early);
		// hide the row instead of exposing a dead control.
		if (OS.GetName() == "Android")
		{
			resLabel.Visible = false;
			resolutionOption.Visible = false;
		}

		var fpsRow = CreateRow(displayGroup, out fpsLabel);
		frameRateOption = new OptionButton();
		for (int i = 0; i < FrameRateHelper.FrameRates.Count; i++)
		{
			frameRateOption.AddItem(FrameRateHelper.FrameRates[i] + " FPS", i);
		}
		frameRateOption.Select(FrameRateHelper.frame_rate_index);
		frameRateOption.ItemSelected += OnFrameRateSelected;
		frameRateOption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		fpsRow.AddChild(frameRateOption);

		// 垂直同步：Godot 仅 Forward+/Mobile 渲染方法支持关闭；Compatibility 下关闭
		// 会被回退为 Enabled。提示行按实际条件显示，不承诺关闭一定生效。
		var vsyncRow = CreateRow(displayGroup, out vsyncLabel);
		vsyncToggle = new CheckButton();
		vsyncToggle.ButtonPressed = VSyncHelper.Enabled;
		vsyncToggle.CustomMinimumSize = new Vector2(120, 44);
		vsyncToggle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		vsyncToggle.Toggled += OnVSyncToggled;
		vsyncRow.AddChild(vsyncToggle);

		vsyncHintLabel = new Label();
		vsyncHintLabel.AddThemeFontSizeOverride("font_size", 12);
		vsyncHintLabel.AddThemeColorOverride("font_color", GEmueraTheme.TextSecondary);
		vsyncHintLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		displayGroup.AddChild(vsyncHintLabel);
		// 初始文案与可见性（ApplyLanguageTexts 在 _Ready 末尾还会再刷新一次，幂等）。
		RefreshVSyncHint();

		// ---- 屏幕方向锁定（仅 Android 显示；默认关闭，保持原有 Sensor 行为）----
		var lockLandscapeRow = CreateRow(displayGroup, out lockLandscapeLabel);
		lockLandscapeToggle = new CheckButton();
		lockLandscapeToggle.ButtonPressed = ScreenOrientationSettings.LockLandscape;
		lockLandscapeToggle.CustomMinimumSize = new Vector2(120, 44);
		lockLandscapeToggle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		lockLandscapeToggle.TooltipText = MultiLanguage.Get("OptionWindow.LockLandscapeHint",
			"Keep the app in landscape and stop it from following the phone's rotation. Turn off to allow free rotation again.");
		lockLandscapeToggle.Toggled += OnLockLandscapeToggled;
		lockLandscapeRow.AddChild(lockLandscapeToggle);
		// 桌面端没有屏幕方向概念，隐藏整行。
		if (OS.GetName() != "Android")
		{
			lockLandscapeLabel.Visible = false;
			lockLandscapeToggle.Visible = false;
		}

		// ---- 移动端布局诊断（排障用，默认关闭；开关存 user://settings.cfg）----
		var mobileLayoutGroup = CreateGroup(content, out mobileLayoutGroupTitle);
		var mobileLayoutLoggingRow = CreateRow(mobileLayoutGroup, out mobileLayoutLoggingLabel);
		mobileLayoutLoggingToggle = new CheckButton();
		mobileLayoutLoggingToggle.ButtonPressed = MobileLayoutDiagnosticsSettings.LoggingEnabled;
		mobileLayoutLoggingToggle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		mobileLayoutLoggingToggle.CustomMinimumSize = new Vector2(120, 44);
		mobileLayoutLoggingToggle.TooltipText = MultiLanguage.Get("OptionWindow.MobileLayoutLoggingHint",
			"Log rotation, system small-window, and scroll reconciliation diagnostics (troubleshooting only, off by default).");
		mobileLayoutLoggingToggle.Toggled += OnMobileLayoutLoggingToggled;
		mobileLayoutLoggingRow.AddChild(mobileLayoutLoggingToggle);

		var mobileLayoutPanelRow = CreateRow(mobileLayoutGroup, out mobileLayoutPanelLabel);
		mobileLayoutPanelToggle = new CheckButton();
		mobileLayoutPanelToggle.ButtonPressed = MobileLayoutDiagnosticsSettings.PanelEnabled;
		mobileLayoutPanelToggle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		mobileLayoutPanelToggle.CustomMinimumSize = new Vector2(120, 44);
		mobileLayoutPanelToggle.TooltipText = MultiLanguage.Get("OptionWindow.MobileLayoutPanelHint",
			"Shows live layout state in the top-left corner (troubleshooting only, off by default).");
		mobileLayoutPanelToggle.Toggled += OnMobileLayoutPanelToggled;
		mobileLayoutPanelRow.AddChild(mobileLayoutPanelToggle);

		mobileLayoutHintLabel = new Label();
		mobileLayoutHintLabel.AddThemeFontSizeOverride("font_size", 12);
		mobileLayoutHintLabel.AddThemeColorOverride("font_color", GEmueraTheme.TextSecondary);
		mobileLayoutHintLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		mobileLayoutHintLabel.Text = MultiLanguage.Get("OptionWindow.MobileLayoutPanelHint",
			"Shows live layout state in the top-left corner (troubleshooting only, off by default).");
		mobileLayoutGroup.AddChild(mobileLayoutHintLabel);

		// ---- Quick: 快捷按钮宽度 / 快捷字体 ----
		var quickGroup = CreateGroup(content, out quickGroupTitle);

		var quickWidthRow = CreateRow(quickGroup, out quickWidthLabel);
		quickButtonWidthSlider = new HSlider();
		quickButtonWidthSlider.MinValue = QuickButtons.MinQuickButtonWidth;
		quickButtonWidthSlider.MaxValue = QuickButtons.MaxQuickButtonWidth;
		quickButtonWidthSlider.Step = 1;
		quickButtonWidthSlider.Value = QuickButtons.ConfiguredButtonWidth;
		quickButtonWidthSlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		quickButtonWidthSlider.CustomMinimumSize = new Vector2(120, 44);
		quickButtonWidthSlider.ValueChanged += OnQuickButtonWidthChanged;
		quickWidthRow.AddChild(quickButtonWidthSlider);
		quickButtonWidthLabel = CreateValueLabel();
		quickButtonWidthLabel.Text = quickButtonWidthSlider.Value.ToString();
		quickWidthRow.AddChild(quickButtonWidthLabel);

		var quickFontRow = CreateRow(quickGroup, out quickFontLabel);
		quickFontSizeSlider = new HSlider();
		quickFontSizeSlider.MinValue = QuickButtons.MinQuickButtonFontSize;
		quickFontSizeSlider.MaxValue = QuickButtons.MaxQuickButtonFontSize;
		quickFontSizeSlider.Step = 1;
		quickFontSizeSlider.Value = QuickButtons.ConfiguredFontSize;
		quickFontSizeSlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		quickFontSizeSlider.CustomMinimumSize = new Vector2(120, 44);
		quickFontSizeSlider.ValueChanged += OnQuickFontSizeChanged;
		quickFontRow.AddChild(quickFontSizeSlider);
		quickFontSizeLabel = CreateValueLabel();
		quickFontSizeLabel.Text = quickFontSizeSlider.Value.ToString();
		quickFontRow.AddChild(quickFontSizeLabel);

		// 面板翻转：默认靠右（右下角），翻转后靠左（左下角，纯位置换边不镜像，
		// 宽度调节条同步翻到面板内侧）。即时生效。
		var quickFlipRow = CreateRow(quickGroup, out quickFlipLabel);
		quickFlipToggle = new CheckButton();
		quickFlipToggle.ButtonPressed = QuickButtons.FlipEnabled;
		quickFlipToggle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		quickFlipToggle.CustomMinimumSize = new Vector2(120, 44);
		quickFlipToggle.TooltipText = MultiLanguage.Get("OptionWindow.QuickFlipHint", "Move the quick button panel from the right edge to the left edge; the width resize strip flips too.");
		quickFlipToggle.Toggled += OnQuickFlipToggled;
		quickFlipRow.AddChild(quickFlipToggle);

		// 面板悬浮：桌面端用 Godot Window 组件承载（原生标题栏拖动/关闭）；
		// 移动端用画布内浮层 + 顶部拖动条（不依赖嵌入 Window，Android 同样可用）。
		var quickFloatingRow = CreateRow(quickGroup, out quickFloatingLabel);
		quickFloatingToggle = new CheckButton();
		quickFloatingToggle.ButtonPressed = QuickButtons.FloatingEnabled;
		quickFloatingToggle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		quickFloatingToggle.CustomMinimumSize = new Vector2(120, 44);
		quickFloatingToggle.TooltipText = MultiLanguage.Get("OptionWindow.QuickFloatingHint", "Show the quick button panel as a floating panel: a native window on desktop, a draggable in-canvas overlay on mobile.");
		quickFloatingToggle.Toggled += OnQuickFloatingToggled;
		quickFloatingRow.AddChild(quickFloatingToggle);

		// ---- Input: 滚动灵敏度 / 双指缩放 ----
		var inputGroup = CreateGroup(content, out inputGroupTitle);

		var sensitivityRow = CreateRow(inputGroup, out sensitivityLabel);
		buttonDragSensitivitySlider = new HSlider();
		buttonDragSensitivitySlider.MinValue = 0.5;
		buttonDragSensitivitySlider.MaxValue = 2.0;
		buttonDragSensitivitySlider.Step = 0.05;
		buttonDragSensitivitySlider.Value = EmueraContent.ContentDragSensitivity;
		buttonDragSensitivitySlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		buttonDragSensitivitySlider.CustomMinimumSize = new Vector2(120, 44);
		buttonDragSensitivitySlider.ValueChanged += OnButtonDragSensitivityChanged;
		sensitivityRow.AddChild(buttonDragSensitivitySlider);
		buttonDragSensitivityLabel = CreateValueLabel();
		buttonDragSensitivityLabel.Text = buttonDragSensitivitySlider.Value.ToString("0.00") + "x";
		sensitivityRow.AddChild(buttonDragSensitivityLabel);

		var vcSensitivityRow = CreateRow(inputGroup, out virtualCursorSensitivityLabel);
		virtualCursorSensitivitySlider = new HSlider();
		virtualCursorSensitivitySlider.MinValue = VirtualMouse.MinCursorSensitivity;
		virtualCursorSensitivitySlider.MaxValue = VirtualMouse.MaxCursorSensitivity;
		virtualCursorSensitivitySlider.Step = 0.05;
		virtualCursorSensitivitySlider.Value = VirtualMouse.ConfiguredSensitivity;
		virtualCursorSensitivitySlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		virtualCursorSensitivitySlider.CustomMinimumSize = new Vector2(120, 44);
		virtualCursorSensitivitySlider.ValueChanged += OnVirtualCursorSensitivityChanged;
		vcSensitivityRow.AddChild(virtualCursorSensitivitySlider);
		virtualCursorSensitivityValue = CreateValueLabel();
		virtualCursorSensitivityValue.Text = VirtualMouse.ConfiguredSensitivity.ToString("0.00") + "x";
		vcSensitivityRow.AddChild(virtualCursorSensitivityValue);

		// 虚拟鼠标缩放大小（需求：默认 0.167，范围 0.1~0.2）。应用于 main.tscn 的
		// VirtualMouse（Node2D 根缩放会连带缩放子 Sprite 与子 Area2D 碰撞区域，区域局部变换不变）。
		var vmScaleRow = CreateRow(inputGroup, out virtualMouseScaleLabel);
		virtualMouseScaleSlider = new HSlider();
		virtualMouseScaleSlider.MinValue = VirtualMouse.MinScale;
		virtualMouseScaleSlider.MaxValue = VirtualMouse.MaxScale;
		virtualMouseScaleSlider.Step = 0.001;
		virtualMouseScaleSlider.Value = VirtualMouse.ConfiguredScale;
		virtualMouseScaleSlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		virtualMouseScaleSlider.CustomMinimumSize = new Vector2(120, 44);
		virtualMouseScaleSlider.ValueChanged += OnVirtualMouseScaleChanged;
		vmScaleRow.AddChild(virtualMouseScaleSlider);
		virtualMouseScaleValue = CreateValueLabel();
		virtualMouseScaleValue.Text = VirtualMouse.ConfiguredScale.ToString("0.000");
		vmScaleRow.AddChild(virtualMouseScaleValue);

		// 虚拟鼠标机身透明度（需求：0.4~1.0，默认 1.0）。只改 Sprite Modulate.A，命中区域不变。
		var vmOpacityRow = CreateRow(inputGroup, out virtualMouseOpacityLabel);
		virtualMouseOpacitySlider = new HSlider();
		virtualMouseOpacitySlider.MinValue = VirtualMouse.MinOpacity;
		virtualMouseOpacitySlider.MaxValue = VirtualMouse.MaxOpacity;
		virtualMouseOpacitySlider.Step = 0.01;
		virtualMouseOpacitySlider.Value = VirtualMouse.ConfiguredOpacity;
		virtualMouseOpacitySlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		virtualMouseOpacitySlider.CustomMinimumSize = new Vector2(120, 44);
		virtualMouseOpacitySlider.ValueChanged += OnVirtualMouseOpacityChanged;
		vmOpacityRow.AddChild(virtualMouseOpacitySlider);
		virtualMouseOpacityValue = CreateValueLabel();
		virtualMouseOpacityValue.Text = VirtualMouse.ConfiguredOpacity.ToString("0.00");
		vmOpacityRow.AddChild(virtualMouseOpacityValue);

		var pinchZoomRow = CreateRow(inputGroup, out pinchZoomLabel);
		pinchZoomToggle = new CheckButton();
		pinchZoomToggle.ButtonPressed = EmueraContent.ContentPinchZoomEnabled;
		pinchZoomToggle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		pinchZoomToggle.CustomMinimumSize = new Vector2(120, 44);
		pinchZoomToggle.Toggled += OnPinchZoomToggled;
		pinchZoomRow.AddChild(pinchZoomToggle);

		// ---- System: 语言 ----
		var systemGroup = CreateGroup(content, out systemGroupTitle);

		var langRow = CreateRow(systemGroup, out langLabel);
		languageOption = new OptionButton();
		for (int i = 0; i < languages.Length; i++)
		{
			languageOption.AddItem(languageNames[i], i);
		}
		languageOption.Select(GetLanguageIndex(MultiLanguage.CurrentLanguage));
		languageOption.ItemSelected += OnLanguageSelected;
		languageOption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		langRow.AddChild(languageOption);

		// 高级调试区：emuera.config 查看/编辑（默认折叠、内容懒构建；
		// 实现见 OptionWindow.EmueraConfig.cs，放在 System 组之后、Close 之前）。
		BuildEmueraConfigSection(content);
		Label[] headings = { displayGroupTitle, mobileLayoutGroupTitle, quickGroupTitle, inputGroupTitle, systemGroupTitle };
		var destinations = new System.Collections.Generic.List<Control>();
		void RefreshSections()
		{
			settingsSearch.PlaceholderText = MultiLanguage.Get("Settings.Find", "Search settings…");
			var query = settingsSearch.Text.Trim();
			sectionPicker.Clear();
			destinations.Clear();
			sectionPicker.AddItem(MultiLanguage.Get("Settings.Jump", "Jump to section…"));
			foreach (var heading in headings)
			{
				if (query.Length == 0 || SettingMatches(heading.Text, query))
				{
					destinations.Add(heading);
					sectionPicker.AddItem(heading.Text);
				}
				if (query.Length == 0) continue;
				foreach (var child in heading.GetParent().GetChildren())
				{
					if (child is not HBoxContainer row || !row.Visible) continue;
					foreach (var field in row.GetChildren())
					{
						if (field is not Label label || !SettingMatches(label.Text, query)) continue;
						destinations.Add(row);
						sectionPicker.AddItem(heading.Text + " · " + label.Text);
						break;
					}
				}
			}
			if (query.Length > 0)
				sectionPicker.SetItemText(0, destinations.Count == 0 ? MultiLanguage.Get("Settings.None", "No matching settings") : destinations.Count + " · " + sectionPicker.GetItemText(1));
			sectionPicker.Select(0);
		}
		settingsSearch.TextChanged += _ =>
		{
			RefreshSections();
			if (destinations.Count > 0) scroll.EnsureControlVisible(destinations[0]);
		};
		sectionPicker.ItemSelected += index =>
		{
			if (index > 0 && index <= destinations.Count) scroll.EnsureControlVisible(destinations[(int)index - 1]);
			sectionPicker.Select(0);
		};
		sectionPicker.VisibilityChanged += RefreshSections;
		sectionPicker.GetPopup().AboutToPopup += RefreshSections;
		Callable.From(RefreshSections).CallDeferred();

		// Close button: pinned footer outside the scroll area.
		closeBtn = new Button();
		EmueraContent.StyleButton(closeBtn);
		closeBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		closeBtn.Pressed += HidePopup;
		rootVBox.AddChild(closeBtn);

		ApplyLanguageTexts();
	}

	/// <summary>分组容器：次级文字色标题 + 1px 分隔线，组内行间距 8。</summary>
	static bool SettingMatches(string label, string query) => label.Contains(query.Trim(), System.StringComparison.OrdinalIgnoreCase);

	VBoxContainer CreateGroup(VBoxContainer parent, out Label titleLabel)
	{
		var group = new VBoxContainer();
		group.AddThemeConstantOverride("separation", 8);
		parent.AddChild(group);

		titleLabel = new Label();
		titleLabel.AddThemeColorOverride("font_color", GEmueraTheme.TextSecondary);
		titleLabel.AddThemeFontSizeOverride("font_size", 15);
		group.AddChild(titleLabel);

		var sep = new HSeparator();
		sep.AddThemeStyleboxOverride("separator", SeparatorStyle());
		group.AddChild(sep);

		return group;
	}

	/// <summary>组内行：描述 label 固定宽度对齐（160px），控件由调用方 ExpandFill。</summary>
	HBoxContainer CreateRow(VBoxContainer group, out Label descLabel)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);
		group.AddChild(row);

		descLabel = new Label();
		descLabel.CustomMinimumSize = new Vector2(160, 0);
		descLabel.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		row.AddChild(descLabel);

		return row;
	}

	/// <summary>行尾值 label：右对齐、次级文字色、固定最小宽度。</summary>
	Label CreateValueLabel()
	{
		var label = new Label();
		label.CustomMinimumSize = new Vector2(56, 0);
		label.HorizontalAlignment = HorizontalAlignment.Right;
		label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		label.AddThemeColorOverride("font_color", GEmueraTheme.TextSecondary);
		return label;
	}

	static StyleBox SeparatorStyle()
	{
		var line = new StyleBoxLine();
		line.Vertical = false; // 水平分隔线（HSeparator 用）
		line.Color = GEmueraTheme.Border;
		line.Thickness = 1;
		return line;
	}

	static void SetMargins(MarginContainer margin, int padding)
	{
		margin.AddThemeConstantOverride("margin_left", padding);
		margin.AddThemeConstantOverride("margin_top", padding);
		margin.AddThemeConstantOverride("margin_right", padding);
		margin.AddThemeConstantOverride("margin_bottom", padding);
	}

	// Re-read every MultiLanguage-driven description label and group title.
	// Value labels (slider-derived numbers) are intentionally untouched.
	// Idempotent.
	void ApplyLanguageTexts()
	{
		if (uiScaleLabel != null)
		{
			uiScaleLabel.Text = MultiLanguage.Get("OptionWindow.UiScale", "UI Scale");
			if (uiScaleSlider != null)
				uiScaleSlider.TooltipText = MultiLanguage.Get("OptionWindow.UiScaleHint",
					"调整界面整体大小，不影响游戏画面。");
		}
		if (fontLabel != null)
		{
			fontLabel.Text = MultiLanguage.Get("OptionWindow.FontSize", "Font Size");
			if (fontSizeSlider != null)
				fontSizeSlider.TooltipText = MultiLanguage.Get("OptionWindow.FontSizeHint",
					"调整文字排版字号：文字按新字号重新渲染（清晰不糊），行高与 PRINTC 分栏按比例重算；仅对之后输出的行生效，图片不缩放。整体画面缩放（含图片）请用缩放板。");
		}
		if (followOrientationLabel != null)
		{
			followOrientationLabel.Text = MultiLanguage.Get("OptionWindow.FollowOrientation", "自动旋转（跟随手机）");
			if (followOrientationToggle != null)
				followOrientationToggle.TooltipText = MultiLanguage.Get(
					"OptionWindow.FollowOrientationHint",
					"开启后即使系统开启了方向锁定，转动手机也会旋转整个界面。");
		}
		if (rotateScreenLabel != null)
		{
			rotateScreenLabel.Text = MultiLanguage.Get("OptionWindow.RotateScreen", "旋转屏幕");
			if (rotateScreenButton != null)
			{
				rotateScreenButton.Text = MultiLanguage.Get("OptionWindow.RotateScreen", "旋转屏幕");
				rotateScreenButton.TooltipText = MultiLanguage.Get(
					"OptionWindow.RotateScreenHint",
					"手动把整个界面旋转 90°（会关闭「跟随手机朝向」，改为固定方向）。");
			}
		}
		if (quickWidthLabel != null)
			quickWidthLabel.Text = MultiLanguage.Get("OptionWindow.QuickButtonWidth", "Quick Width");
		if (quickFontLabel != null)
			quickFontLabel.Text = MultiLanguage.Get("OptionWindow.QuickFontSize", "Quick Font");
		if (sensitivityLabel != null)
			sensitivityLabel.Text = MultiLanguage.Get("OptionWindow.ButtonDragSensitivity", "Scroll Sensitivity");
		if (virtualCursorSensitivityLabel != null)
			virtualCursorSensitivityLabel.Text = MultiLanguage.Get("OptionWindow.VirtualCursorSensitivity", "Cursor Sensitivity");
		if (virtualMouseScaleLabel != null)
			virtualMouseScaleLabel.Text = MultiLanguage.Get("OptionWindow.VirtualMouseScale", "Virtual Mouse Scale");
		if (virtualMouseOpacityLabel != null)
			virtualMouseOpacityLabel.Text = MultiLanguage.Get("OptionWindow.VirtualMouseOpacity", "Mouse Opacity");
		if (pinchZoomLabel != null)
			pinchZoomLabel.Text = MultiLanguage.Get("OptionWindow.PinchZoom", "Pinch Zoom");
		if (quickFlipLabel != null)
			quickFlipLabel.Text = MultiLanguage.Get("OptionWindow.QuickFlip", "Quick Panel Flip");
		if (quickFloatingLabel != null)
			quickFloatingLabel.Text = MultiLanguage.Get("OptionWindow.QuickFloating", "Quick Floating Window");
		if (quickFloatingToggle != null)
			quickFloatingToggle.TooltipText = MultiLanguage.Get(
				"OptionWindow.QuickFloatingHint",
				"Show the quick button panel as a floating panel: a native window with a standard title bar on desktop, or a draggable in-canvas overlay with a top drag bar on mobile (position is remembered). Button sizing stays as configured.");
		if (maxLinesTextLabel != null)
			maxLinesTextLabel.Text = MultiLanguage.Get("OptionWindow.MaxVisibleLines", "Max Lines");
		if (gameViewLeftPaddingLabel != null)
			gameViewLeftPaddingLabel.Text = MultiLanguage.Get("OptionWindow.GameViewLeftPadding", "Left Padding");
		if (gameViewRightPaddingLabel != null)
			gameViewRightPaddingLabel.Text = MultiLanguage.Get("OptionWindow.GameViewRightPadding", "Right Padding");
		if (gameViewPaddingHintLabel != null)
		{
			string paddingHint = MultiLanguage.Get(
				"OptionWindow.GameViewPaddingHint",
				"Mobile only: positive values add padding and negative values remove it; use when the safe-area padding on full-screen or curved-edge phones displays incorrectly.");
			gameViewPaddingHintLabel.Text = paddingHint;
			if (gameViewLeftPaddingSlider != null) gameViewLeftPaddingSlider.TooltipText = paddingHint;
			if (gameViewLeftPaddingValue != null) gameViewLeftPaddingValue.TooltipText = paddingHint;
			if (gameViewLeftPaddingLabel != null) gameViewLeftPaddingLabel.TooltipText = paddingHint;
			if (gameViewRightPaddingSlider != null) gameViewRightPaddingSlider.TooltipText = paddingHint;
			if (gameViewRightPaddingValue != null) gameViewRightPaddingValue.TooltipText = paddingHint;
			if (gameViewRightPaddingLabel != null) gameViewRightPaddingLabel.TooltipText = paddingHint;
		}
		if (resLabel != null)
			resLabel.Text = MultiLanguage.Get("OptionWindow.Resolution", "Resolution");
		if (fpsLabel != null)
			fpsLabel.Text = MultiLanguage.Get("OptionWindow.FrameRate", "Frame Rate");
		if (vsyncLabel != null)
			vsyncLabel.Text = MultiLanguage.Get("OptionWindow.VSync", "V-Sync");
		if (lockLandscapeLabel != null)
			lockLandscapeLabel.Text = MultiLanguage.Get("OptionWindow.LockLandscape", "Lock Landscape");
		if (lockLandscapeToggle != null)
			lockLandscapeToggle.TooltipText = MultiLanguage.Get("OptionWindow.LockLandscapeHint",
				"Keep the app in landscape and stop it from following the phone's rotation. Turn off to allow free rotation again.");
		// 提示文案与可见性统一由 RefreshVSyncHint 刷新（语言切换时也走这里）。
		if (vsyncHintLabel != null)
			RefreshVSyncHint();
		if (langLabel != null)
			langLabel.Text = MultiLanguage.Get("OptionWindow.Language", "Language");
		if (closeBtn != null)
			closeBtn.Text = MultiLanguage.Get("OptionWindow.Close", "Close");
		if (displayGroupTitle != null)
			displayGroupTitle.Text = MultiLanguage.Get("OptionWindow.GroupDisplay", "Display");
		if (quickGroupTitle != null)
			quickGroupTitle.Text = MultiLanguage.Get("OptionWindow.GroupQuick", "Quick");
		if (inputGroupTitle != null)
			inputGroupTitle.Text = MultiLanguage.Get("OptionWindow.GroupInput", "Input");
		if (systemGroupTitle != null)
			systemGroupTitle.Text = MultiLanguage.Get("OptionWindow.GroupSystem", "System");
		// 「高级：emuera.config」调试区（折叠未构建时只刷新标题；见 OptionWindow.EmueraConfig.cs）。
		if (mobileLayoutGroupTitle != null)
			mobileLayoutGroupTitle.Text = MultiLanguage.Get("OptionWindow.MobileLayoutGroup", "Mobile Layout Diagnostics");
		if (mobileLayoutLoggingLabel != null)
			mobileLayoutLoggingLabel.Text = MultiLanguage.Get("OptionWindow.MobileLayoutLogging", "Layout Diagnostics Log");
		if (mobileLayoutPanelLabel != null)
			mobileLayoutPanelLabel.Text = MultiLanguage.Get("OptionWindow.MobileLayoutPanel", "Layout State Panel");
		if (mobileLayoutHintLabel != null)
			mobileLayoutHintLabel.Text = MultiLanguage.Get("OptionWindow.MobileLayoutPanelHint", "Shows live layout state in the top-left corner (troubleshooting only, off by default).");
		if (headerTitleLabel != null)
			headerTitleLabel.Text = "⋮⋮  " + MultiLanguage.Get("EmueraContent.Options", "Settings");
		if (headerDragGrip != null)
			headerDragGrip.TooltipText = MultiLanguage.Get("Overlay.DragToMove", "Drag to move");
		if (headerResetButton != null)
			headerResetButton.TooltipText = MultiLanguage.Get("Overlay.ResetLayout", "Reset position & size");
		if (headerCloseButton != null)
			headerCloseButton.TooltipText = MultiLanguage.Get("QuickButtons.Close", "Close");
		if (cornerResizeGrip != null)
			cornerResizeGrip.TooltipText = MultiLanguage.Get("Overlay.DragToResize", "Drag to resize");
		ApplyEmueraConfigLanguageTexts();
	}

	public bool IsShow => overlayLayer != null && GodotObject.IsInstanceValid(overlayLayer) && overlayLayer.Visible;

	public void HidePopup()
	{
		if (overlayLayer == null || !GodotObject.IsInstanceValid(overlayLayer) || !overlayLayer.Visible)
			return;
		overlayLayer.Visible = false;
		EmitSignal(SignalName.PopupClosed);
	}

	public void ShowPopup()
	{
		SyncFontSizeFromCore();
		SyncVirtualMouseScaleSlider();
		if (overlayLayer != null && GodotObject.IsInstanceValid(overlayLayer))
			overlayLayer.Visible = true;
		ClampPopupToSafeArea();
		CallDeferred(nameof(ClampPopupToSafeArea));
		EmitSignal(SignalName.PopupOpened);
	}

	void SyncVirtualMouseScaleSlider()
	{
		if (virtualMouseScaleSlider == null)
			return;
		virtualMouseScaleSlider.SetBlockSignals(true);
		virtualMouseScaleSlider.MinValue = VirtualMouse.MinScale;
		virtualMouseScaleSlider.MaxValue = VirtualMouse.MaxScale;
		virtualMouseScaleSlider.Value = VirtualMouse.ConfiguredScale;
		virtualMouseScaleSlider.SetBlockSignals(false);
		if (virtualMouseScaleValue != null)
			virtualMouseScaleValue.Text = VirtualMouse.ConfiguredScale.ToString("0.000");
	}

	void OnBackdropGuiInput(InputEvent @event)
	{
		if (!IsShow)
			return;
		bool clicked = (@event is InputEventMouseButton mb && mb.Pressed)
			|| (@event is InputEventScreenTouch touch && touch.Pressed);
		if (clicked)
		{
			HidePopup();
			GetViewport()?.SetInputAsHandled();
		}
	}

	void OnPopupDragged(Vector2 delta, Vector2 _)
	{
		if (popupPanel == null || !GodotObject.IsInstanceValid(popupPanel))
			return;
		if (!hasCustomPosition)
		{
			customPosition = popupPanel.Position;
			hasCustomPosition = true;
		}
		customPosition += delta;
		ClampPopupToSafeArea();
	}

	void OnPopupResized(Vector2 delta, Vector2 _)
	{
		if (popupPanel == null || !GodotObject.IsInstanceValid(popupPanel))
			return;
		if (!hasCustomSize)
		{
			customSize = popupPanel.Size;
			hasCustomSize = true;
		}
		customSize += delta;
		ClampPopupToSafeArea();
	}

	void ResetPopupLayout()
	{
		hasCustomPosition = false;
		hasCustomSize = false;
		ClampPopupToSafeArea();
	}

	public void RefreshSafeAreaLayout()
	{
		if (IsShow)
			ClampPopupToSafeArea();
	}

	void ClampPopupToSafeArea()
	{
		if (popupPanel == null || !GodotObject.IsInstanceValid(popupPanel))
			return;

		Rect2 safeRect = EmueraContent.GetSafeViewportRect(GetViewport());
		float maxW = Mathf.Max(MinPopupWidth, safeRect.Size.X - 20f);
		float maxH = Mathf.Max(MinPopupHeight, safeRect.Size.Y - 20f);
		Vector2 desiredSize = hasCustomSize ? customSize : new Vector2(PopupSize.X, PopupSize.Y);
		Vector2 clampedSize = new Vector2(
			Mathf.Clamp(desiredSize.X, MinPopupWidth, maxW),
			Mathf.Clamp(desiredSize.Y, MinPopupHeight, maxH));
		if (hasCustomSize)
			customSize = clampedSize;
		popupPanel.CustomMinimumSize = Vector2.Zero;
		popupPanel.Size = clampedSize;

		Vector2 desiredPos = hasCustomPosition
			? customPosition
			: new Vector2(
				safeRect.Position.X + (safeRect.Size.X - clampedSize.X) * 0.5f,
				safeRect.Position.Y + (safeRect.Size.Y - clampedSize.Y) * 0.5f);
		Vector2 clampedPos = OverlayGestureGrip.ClampPositionToSafeRect(desiredPos, clampedSize, safeRect, 10f);
		if (hasCustomPosition)
			customPosition = clampedPos;
		popupPanel.Position = clampedPos;
	}

	static string FormatUiScalePercent(float scale)
	{
		return Mathf.RoundToInt(scale * 100) + "%";
	}

	// 拖动中实时预览：只改运行态不写盘（ConfigFile.Save 每帧写文件代价高）。
	// 缩放变化会让弹窗在画布单位下超出可视区，deferred 钳位保持可见。
	void OnUiScaleChanged(double value)
	{
		float scale = (float)value;
		UiScaleHelper.SetScale(scale, persist: false);
		if (uiScaleValue != null)
			uiScaleValue.Text = FormatUiScalePercent(scale);
		EmueraContent.instance?.NotifyUiScaleChanged();
		CallDeferred(nameof(ClampPopupToSafeArea));
	}

	// 拖动结束才持久化；弹窗开着时整体缩放已变，重新钳位到安全区。
	void OnUiScaleDragEnded(bool valueChanged)
	{
		UiScaleHelper.SetScale((float)uiScaleSlider.Value, persist: true);
		EmueraContent.instance?.NotifyUiScaleChanged();
		CallDeferred(nameof(ClampPopupToSafeArea));
	}

	void OnFollowOrientationToggled(bool enabled)
	{
		AndroidWindowOrientationController.FollowDeviceOrientation = enabled;
	}

	void OnRotateScreenPressed()
	{
		// 由对话框决定「永久/仅本次」；应用后回调把开关显示同步为真实状态。
		RotateChoiceDialog.Show(this, SyncFollowOrientationToggle);
	}

	void SyncFollowOrientationToggle()
	{
		if (followOrientationToggle == null)
			return;
		followOrientationToggle.SetBlockSignals(true);
		followOrientationToggle.ButtonPressed = AndroidWindowOrientationController.FollowDeviceOrientation;
		followOrientationToggle.SetBlockSignals(false);
	}

	// 打开设置时显示当前核心字号（Config.FontSize），与缩放板倍率无换算关系。
	void SyncFontSizeFromCore()
	{
		if (fontSizeSlider == null || fontSizeLabel == null)
			return;
		int size = Mathf.Clamp(EmueraContent.instance != null
			? EmueraContent.instance.ConsoleFontSize
			: (MinorShift.Emuera.Config.FontSize > 0 ? MinorShift.Emuera.Config.FontSize : 18),
			EmueraContent.FontSizeRequestMin, EmueraContent.FontSizeRequestMax);
		fontSizeSlider.SetBlockSignals(true);
		fontSizeSlider.Value = size;
		fontSizeSlider.SetBlockSignals(false);
		fontSizeLabel.Text = size.ToString();
	}

	void OnFontSizeChanged(double value)
	{
		int requested = Mathf.Clamp((int)System.Math.Round(value), EmueraContent.FontSizeRequestMin, EmueraContent.FontSizeRequestMax);
		fontSizeLabel.Text = requested.ToString();
		// XEmuera 排版级缩放：核心字号运行时重设，行高/PRINTC 按比例重算、文字重渲染；
		// 解释器空闲帧应用，仅新输出行生效（会话内有效，不写回 emuera.config）。
		EmueraContent.instance?.RequestFontSize(requested);
	}

	void OnQuickButtonWidthChanged(double value)
	{
		int width = (int)value;
		quickButtonWidthLabel.Text = width.ToString();
		QuickButtons.ConfiguredButtonWidth = width;
		EmueraContent.instance?.RefreshQuickButtonSettings();
	}

	void OnQuickFontSizeChanged(double value)
	{
		int size = (int)value;
		quickFontSizeLabel.Text = size.ToString();
		QuickButtons.ConfiguredFontSize = size;
		EmueraContent.instance?.RefreshQuickButtonSettings();
	}

	void OnQuickFlipToggled(bool enabled)
	{
		QuickButtons.FlipEnabled = enabled;
		EmueraContent.instance?.RefreshQuickButtonSettings();
		// 悬浮窗/浮层不走锚点布局，需显式镜像位置，否则开关拨了没有可见变化。
		EmueraContent.instance?.NotifyQuickFlipChanged();
	}

	void OnQuickFloatingToggled(bool enabled)
	{
		QuickButtons.FloatingEnabled = enabled;
		EmueraContent.instance?.RefreshQuickHost();
	}

	void OnButtonDragSensitivityChanged(double value)
	{
		float sensitivity = (float)value;
		buttonDragSensitivityLabel.Text = sensitivity.ToString("0.00") + "x";
		EmueraContent.ContentDragSensitivity = sensitivity;
	}

	void OnVirtualCursorSensitivityChanged(double value)
	{
		float sensitivity = (float)value;
		if (virtualCursorSensitivityValue != null)
			virtualCursorSensitivityValue.Text = sensitivity.ToString("0.00") + "x";
		VirtualMouse.ConfiguredSensitivity = sensitivity;
	}

	void OnVirtualMouseScaleChanged(double value)
	{
		float scale = (float)value;
		if (virtualMouseScaleValue != null)
			virtualMouseScaleValue.Text = scale.ToString("0.000");
		VirtualMouse.ConfiguredScale = scale;
		// 用 Instance 而非 Active：鼠标禁用时 Active 为空，改缩放也要能立即应用/记住；
		// 重新 Enable 时会再 ApplyConfiguredScale 补一次（见 VirtualMouse.Enable）。
		VirtualMouse.Instance?.RefreshScale();
	}

	void OnVirtualMouseOpacityChanged(double value)
	{
		float opacity = (float)value;
		if (virtualMouseOpacityValue != null)
			virtualMouseOpacityValue.Text = opacity.ToString("0.00");
		VirtualMouse.ConfiguredOpacity = opacity;
		VirtualMouse.Instance?.RefreshOpacity();
	}

	void OnMobileLayoutLoggingToggled(bool enabled) => MobileLayoutDiagnosticsSettings.LoggingEnabled = enabled;

	void OnMobileLayoutPanelToggled(bool enabled) => MobileLayoutDiagnosticsSettings.PanelEnabled = enabled;

	void OnPinchZoomToggled(bool enabled)
	{
		EmueraContent.ContentPinchZoomEnabled = enabled;
	}

	void OnMaxVisibleLinesChanged(double value)
	{
		int lines = (int)value;
		maxVisibleLinesLabel.Text = lines.ToString();
		EmueraContent.ConfiguredMaxVisibleLines = lines;
	}

	// 左右留白：拖动即写入 user://settings.cfg 并触发内容区重排（仅移动端生效）。
	void OnGameViewLeftPaddingChanged(double value)
	{
		int padding = (int)value;
		gameViewLeftPaddingValue.Text = FormatGameViewPadding(padding);
		EmueraContent.GameViewLeftPadding = padding;
	}

	void OnGameViewRightPaddingChanged(double value)
	{
		int padding = (int)value;
		gameViewRightPaddingValue.Text = FormatGameViewPadding(padding);
		EmueraContent.GameViewRightPadding = padding;
	}

	static string FormatGameViewPadding(int value)
	{
		return (value > 0 ? "+" : "") + value.ToString() + " px";
	}

	void OnResolutionSelected(long index)
	{
		ResolutionHelper.resolution_index = (int)index;
		ResolutionHelper.Apply();
	}

	void OnFrameRateSelected(long index)
	{
		FrameRateHelper.frame_rate_index = (int)index;
		FrameRateHelper.Apply();
	}

	// 垂直同步：先持久化期望值再应用；Apply 会读回实际模式，失败时由提示行说明。
	void OnVSyncToggled(bool enabled)
	{
		VSyncHelper.Enabled = enabled;
		VSyncHelper.Apply();
		RefreshVSyncHint();
	}

	void OnLockLandscapeToggled(bool enabled)
	{
		// setter 内部会写 user://settings.cfg 并立即向系统应用方向请求。
		ScreenOrientationSettings.LockLandscape = enabled;
	}

	// 提示仅在"请求关闭、但可能被回退"时显示：关闭后（含 Godot Compatibility 渲染器
	// 只支持 Enabled 的情况）才需要解释，默认开启时不占用一行设置说明。
	void RefreshVSyncHint()
	{
		if (vsyncHintLabel == null)
			return;
		vsyncHintLabel.Text = MultiLanguage.Get(
			"OptionWindow.VSyncHint",
			"Godot Compatibility renderer may force V-Sync on; turning it off can fall back to Enabled.");
		vsyncHintLabel.Visible = ShouldShowVSyncHint();
	}

	static bool ShouldShowVSyncHint()
	{
		return !VSyncHelper.Enabled || VSyncHelper.LastRequestUnsupported;
	}

	void OnLanguageSelected(long index)
	{
		MultiLanguage.Load(languages[index]);
		// LanguageChanged already refreshed EmueraContent texts; refresh this
		// window's own description labels as well (idempotent).
		ApplyLanguageTexts();
	}

	int GetLanguageIndex(string lang)
	{
		for (int i = 0; i < languages.Length; i++)
		{
			if (languages[i] == lang)
				return i;
		}
		return 0;
	}
}
