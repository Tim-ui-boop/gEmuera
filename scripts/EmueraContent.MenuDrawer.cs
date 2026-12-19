using Godot;
using System;
using System.Collections.Generic;

// Redesigned in-game system menu pill & drawer:
// - Top-right menu pill: tap to open/close drawer, drag to move anywhere in safe area.
// - Menu drawer: draggable via header bar, freely width+height resizable via corner grip
//   with auto-adapting tile grid columns, scrollable body, and one-tap reset.
// - Tap-outside backdrop scrim, sleek "Processing..." pill badge, and hierarchical Android Back.
public partial class EmueraContent : Control
{
	ColorRect menuDismissBackdrop;
	PanelContainer menuTogglePill;
	OverlayGestureGrip menuToggleGrip;
	OverlayGestureGrip menuDrawerDragGrip;
	OverlayGestureGrip menuDrawerResizeGrip;
	Label menuDrawerTitleLabel;
	Button menuDrawerResetButton;
	Button menuDrawerCloseButton;
	ScrollContainer menuTileScroll;
	GridContainer menuTileGrid;
	readonly List<MenuTileEntry> menuTileEntries = new();

	bool menuPillCustomPositioned;
	Vector2 menuPillPosition;
	bool menuDrawerCustomPositioned;
	Vector2 menuDrawerPosition;
	bool menuDrawerCustomSized;
	Vector2 menuDrawerSize;

	const float MenuPillPadding = 6f;
	const float MenuDrawerMinWidth = 196f;
	const float MenuDrawerMinHeight = 176f;
	const float MenuTileMinWidth = 76f;
	const float MenuTileMinHeight = 58f;
	const int MenuTileSeparation = 6;
	const float MenuDrawerHeaderHeight = 36f;

	sealed class MenuTileEntry
	{
		public Button Button;
		public TextureRect Icon;
		public Label Label;
		public string LangKey;
		public string FallbackText;
		public bool IsToggle;
	}

	MenuTileEntry inputTileEntry;
	MenuTileEntry quickTileEntry;
	MenuTileEntry quickRehomeTileEntry;
	MenuTileEntry autoSkipTileEntry;
	MenuTileEntry scaleTileEntry;
	MenuTileEntry mouseTileEntry;
	MenuTileEntry rotateTileEntry;

	public bool IsModalOverlayBlockingVirtualMouse =>
		menuExpanded
		|| (optionWindow != null && optionWindow.IsShow)
		|| (msgBox != null && msgBox.Visible);

	void BuildModernSystemMenu()
	{
		menuLayer = new CanvasLayer();
		menuLayer.Layer = 100;
		AddChild(menuLayer);

		// Tap-outside backdrop scrim: only visible while the menu drawer is expanded.
		menuDismissBackdrop = new ColorRect();
		menuDismissBackdrop.SetAnchorsPreset(LayoutPreset.FullRect);
		menuDismissBackdrop.Color = new Color(0.03f, 0.04f, 0.07f, 0.36f);
		menuDismissBackdrop.MouseFilter = MouseFilterEnum.Stop;
		menuDismissBackdrop.Visible = false;
		menuDismissBackdrop.GuiInput += OnMenuBackdropGuiInput;
		menuLayer.AddChild(menuDismissBackdrop);

		// Keep menuRoot as a lightweight passive node for SafeAreaApplicator compatibility;
		// actual pill and drawer are independently positioned in safe-area coordinates.
		menuRoot = new BoxContainer();
		menuRoot.MouseFilter = MouseFilterEnum.Ignore;
		menuRoot.Visible = false;
		menuLayer.AddChild(menuRoot);

		// Draggable & resizable floating Menu Drawer card.
		var menuPanel = new PanelContainer();
		menuPanelContainer = menuPanel;
		menuPanel.SetAnchorsPreset(LayoutPreset.TopLeft);
		menuPanel.MouseFilter = MouseFilterEnum.Stop;
		menuPanel.ClipContents = true;
		var menuPanelStyle = GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.Surface, 0.96f),
			GEmueraTheme.BorderStrong,
			GEmueraTheme.CardRadius + 2,
			1,
			14,
			new Vector2(0, 6),
			8, 8, 8, 8);
		menuPanel.AddThemeStyleboxOverride("panel", menuPanelStyle);
		menuPanel.Visible = false;
		menuLayer.AddChild(menuPanel);

		var drawerOverlayRoot = new Control();
		drawerOverlayRoot.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		drawerOverlayRoot.SizeFlagsVertical = SizeFlags.ExpandFill;
		drawerOverlayRoot.MouseFilter = MouseFilterEnum.Pass;
		menuPanel.AddChild(drawerOverlayRoot);

		var drawerVBox = new VBoxContainer();
		drawerVBox.SetAnchorsPreset(LayoutPreset.FullRect);
		drawerVBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		drawerVBox.SizeFlagsVertical = SizeFlags.ExpandFill;
		drawerVBox.AddThemeConstantOverride("separation", 6);
		drawerOverlayRoot.AddChild(drawerVBox);

		// Top header bar: draggable grip + Reset + Close.
		var headerRow = new HBoxContainer();
		headerRow.CustomMinimumSize = new Vector2(0, MenuDrawerHeaderHeight);
		headerRow.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		headerRow.AddThemeConstantOverride("separation", 4);
		drawerVBox.AddChild(headerRow);

		menuDrawerDragGrip = new OverlayGestureGrip
		{
			DragThresholdPx = 4f,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(80, MenuDrawerHeaderHeight),
			MouseDefaultCursorShape = CursorShape.Move,
			TooltipText = MultiLanguage.Get("Overlay.DragToMove", "Drag to move"),
		};
		menuDrawerDragGrip.DragMoved += OnMenuDrawerDragged;
		headerRow.AddChild(menuDrawerDragGrip);

		var dragBarBg = new PanelContainer();
		dragBarBg.SetAnchorsPreset(LayoutPreset.FullRect);
		dragBarBg.MouseFilter = MouseFilterEnum.Ignore;
		dragBarBg.AddThemeStyleboxOverride("panel", GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.SurfaceRaised, 0.78f),
			GEmueraTheme.Border,
			GEmueraTheme.SmallRadius,
			1, 0, null,
			8, 8, 2, 2));
		menuDrawerDragGrip.AddChild(dragBarBg);

		menuDrawerTitleLabel = new Label();
		menuDrawerTitleLabel.Text = "⋮⋮  " + MultiLanguage.Get("EmueraContent.MenuTitle", "Menu");
		menuDrawerTitleLabel.VerticalAlignment = VerticalAlignment.Center;
		menuDrawerTitleLabel.ClipText = true;
		menuDrawerTitleLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		menuDrawerTitleLabel.MouseFilter = MouseFilterEnum.Ignore;
		menuDrawerTitleLabel.AddThemeFontSizeOverride("font_size", 13);
		menuDrawerTitleLabel.AddThemeColorOverride("font_color", GEmueraTheme.TextSecondary);
		dragBarBg.AddChild(menuDrawerTitleLabel);

		menuDrawerResetButton = new Button();
		menuDrawerResetButton.Text = "↺";
		menuDrawerResetButton.FocusMode = FocusModeEnum.None;
		menuDrawerResetButton.CustomMinimumSize = new Vector2(36, 34);
		menuDrawerResetButton.AddThemeFontSizeOverride("font_size", 15);
		menuDrawerResetButton.TooltipText = MultiLanguage.Get("Overlay.ResetLayout", "Reset position & size");
		GEmueraTheme.ApplySystemButton(menuDrawerResetButton);
		menuDrawerResetButton.Pressed += ResetMenuLayout;
		headerRow.AddChild(menuDrawerResetButton);

		menuDrawerCloseButton = new Button();
		menuDrawerCloseButton.Text = "✕";
		menuDrawerCloseButton.FocusMode = FocusModeEnum.None;
		menuDrawerCloseButton.CustomMinimumSize = new Vector2(36, 34);
		menuDrawerCloseButton.AddThemeFontSizeOverride("font_size", 14);
		menuDrawerCloseButton.TooltipText = MultiLanguage.Get("QuickButtons.Close", "Close");
		GEmueraTheme.ApplySystemButton(menuDrawerCloseButton);
		menuDrawerCloseButton.Pressed += () => SetMenuExpanded(false);
		headerRow.AddChild(menuDrawerCloseButton);

		// Scrollable adaptive tile grid so shrinking the drawer never clips tiles.
		menuTileScroll = new ScrollContainer();
		menuTileScroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		menuTileScroll.SizeFlagsVertical = SizeFlags.ExpandFill;
		menuTileScroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
		menuTileScroll.VerticalScrollMode = ScrollContainer.ScrollMode.Auto;
		drawerVBox.AddChild(menuTileScroll);

		menuTileGrid = new GridContainer();
		menuTileGrid.Columns = 4;
		menuTileGrid.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		menuTileGrid.AddThemeConstantOverride("h_separation", MenuTileSeparation);
		menuTileGrid.AddThemeConstantOverride("v_separation", MenuTileSeparation);
		menuTileScroll.AddChild(menuTileGrid);

		// Bottom-right corner resize grip anchored cleanly on top of the drawer corner.
		menuDrawerResizeGrip = OverlayGestureGrip.CreateCornerResizeGrip(
			bottomLeft: false,
			sizePx: 34f,
			tooltip: MultiLanguage.Get("Overlay.DragToResize", "Drag to resize"));
		menuDrawerResizeGrip.AnchorLeft = 1f;
		menuDrawerResizeGrip.AnchorTop = 1f;
		menuDrawerResizeGrip.AnchorRight = 1f;
		menuDrawerResizeGrip.AnchorBottom = 1f;
		menuDrawerResizeGrip.OffsetLeft = -34f;
		menuDrawerResizeGrip.OffsetTop = -34f;
		menuDrawerResizeGrip.OffsetRight = 0f;
		menuDrawerResizeGrip.OffsetBottom = 0f;
		menuDrawerResizeGrip.DragMoved += OnMenuDrawerResized;
		drawerOverlayRoot.AddChild(menuDrawerResizeGrip);

		menuExpandedBar = null;
		menuBar = null;

		// Primary gameplay controls first (easy thumb reach in landscape).
		quickTileEntry = AddMenuTile("res://assets/icons/quick.svg", "EmueraContent.Quick", "Quick", OnQuickTogglePressed, isToggle: true);
		inputTileEntry = AddMenuTile("res://assets/icons/io_input.svg", "EmueraContent.Input", "Input", OnInputTogglePressed, isToggle: true);
		scaleTileEntry = AddMenuTile("res://assets/icons/scale.svg", "EmueraContent.Scale", "Zoom", OnScaleTogglePressed, isToggle: true);
		autoSkipTileEntry = AddMenuTile("res://assets/icons/auto_skip.svg", "EmueraContent.AutoSkip", "Auto", OnAutoSkipTogglePressed, isToggle: true);

		mouseTileEntry = AddMenuTile("res://assets/icons/mouse.svg", "EmueraContent.Mouse", "Mouse", OnVirtualMouseTogglePressed, isToggle: true);
		AddMenuTile("res://assets/icons/options.svg", "EmueraContent.Options", "Settings", OnOptionsPressed, isToggle: false);
		rotateTileEntry = AddMenuTile("res://assets/icons/rotate.svg", "FirstWindow.Rotate", "Rotate", OnRotateScreenPressed, isToggle: false);
		if (OS.GetName() != "Android" && rotateTileEntry?.Button != null)
		{
			rotateTileEntry.Button.Disabled = true;
			rotateTileEntry.Button.Modulate = new Color(1, 1, 1, 0.45f);
		}
		quickRehomeTileEntry = AddMenuTile("res://assets/icons/rehome.svg", "EmueraContent.Rehome", "Rehome", OnQuickRehomePressed, isToggle: false);
		if (quickRehomeTileEntry?.Button != null)
			quickRehomeTileEntry.Button.Disabled = !IsQuickFloatingOverlayActive;

		AddMenuTile("res://assets/icons/menu_save_log.svg", "Reader.Title", "Reader", OpenReader, isToggle: false);
		AddMenuTile("res://assets/icons/menu_save_log.svg", "EmueraContent.SaveLog", "Save Log", OnSaveLogPressed, isToggle: false);
		AddMenuTile("res://assets/icons/Title.svg", "EmueraContent.GotoTitle", "Title", OnGotoTitlePressed, isToggle: false);
		AddMenuTile("res://assets/icons/restart.svg", "EmueraContent.Restart", "Reload", OnRestartPressed, isToggle: false);
		AddMenuTile("res://assets/icons/return.svg", "EmueraContent.Back", "Launcher", OnBackPressed, isToggle: false);
		AddMenuTile("res://assets/icons/exit.svg", "EmueraContent.Exit", "Exit", OnExitPressed, isToggle: false);

		// Draggable floating menu toggle pill (tap = open/close drawer, drag = move anywhere).
		menuTogglePill = new PanelContainer();
		menuTogglePill.SetAnchorsPreset(LayoutPreset.TopLeft);
		menuTogglePill.MouseFilter = MouseFilterEnum.Stop;
		menuTogglePill.CustomMinimumSize = new Vector2(SystemButtonTouchSize + 4, SystemButtonTouchSize + 4);
		menuTogglePill.Size = new Vector2(SystemButtonTouchSize + 4, SystemButtonTouchSize + 4);
		var pillStyle = GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.SurfaceRaised, 0.90f),
			GEmueraTheme.BorderStrong,
			GEmueraTheme.CardRadius,
			1,
			8,
			new Vector2(0, 2),
			2, 2, 2, 2);
		menuTogglePill.AddThemeStyleboxOverride("panel", pillStyle);
		menuLayer.AddChild(menuTogglePill);

		menuToggleGrip = new OverlayGestureGrip
		{
			DragThresholdPx = 10f,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(SystemButtonTouchSize, SystemButtonTouchSize),
			TooltipText = MultiLanguage.Get("EmueraContent.MenuPillHint", "Tap to open menu, drag to move"),
		};
		menuToggleGrip.Tapped += OnMenuTogglePressed;
		menuToggleGrip.DragMoved += OnMenuPillDragged;
		menuTogglePill.AddChild(menuToggleGrip);

		var menuIcon = new TextureRect();
		menuIcon.SetAnchorsPreset(LayoutPreset.FullRect);
		menuIcon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
		menuIcon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
		menuIcon.MouseFilter = MouseFilterEnum.Ignore;
		if (ResourceLoader.Exists("res://assets/icons/menu.svg"))
			menuIcon.Texture = ResourceLoader.Load<Texture2D>("res://assets/icons/menu.svg");
		menuToggleGrip.AddChild(menuIcon);

		menuToggleButton = null;
	}

	MenuTileEntry AddMenuTile(string iconPath, string langKey, string fallbackText, Action callback, bool isToggle)
	{
		var btn = new Button();
		btn.FocusMode = FocusModeEnum.None;
		btn.CustomMinimumSize = new Vector2(MenuTileMinWidth, MenuTileMinHeight);
		btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		btn.MouseFilter = MouseFilterEnum.Stop;
		btn.ClipText = true;
		GEmueraTheme.ApplyButton(btn, GEmueraTheme.SurfaceRaised, GEmueraTheme.Border);

		var vbox = new VBoxContainer();
		vbox.SetAnchorsPreset(LayoutPreset.FullRect);
		vbox.Alignment = BoxContainer.AlignmentMode.Center;
		vbox.MouseFilter = MouseFilterEnum.Ignore;
		vbox.AddThemeConstantOverride("separation", 3);
		btn.AddChild(vbox);

		var icon = new TextureRect();
		icon.CustomMinimumSize = new Vector2(22, 22);
		icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
		icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
		icon.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		icon.MouseFilter = MouseFilterEnum.Ignore;
		if (!string.IsNullOrWhiteSpace(iconPath) && ResourceLoader.Exists(iconPath))
			icon.Texture = ResourceLoader.Load<Texture2D>(iconPath);
		vbox.AddChild(icon);

		var lbl = new Label();
		lbl.Text = MultiLanguage.Get(langKey, fallbackText);
		lbl.HorizontalAlignment = HorizontalAlignment.Center;
		lbl.VerticalAlignment = VerticalAlignment.Center;
		lbl.ClipText = true;
		lbl.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		lbl.MouseFilter = MouseFilterEnum.Ignore;
		lbl.AddThemeFontSizeOverride("font_size", 11);
		lbl.AddThemeColorOverride("font_color", GEmueraTheme.TextSecondary);
		vbox.AddChild(lbl);

		var entry = new MenuTileEntry
		{
			Button = btn,
			Icon = icon,
			Label = lbl,
			LangKey = langKey,
			FallbackText = fallbackText,
			IsToggle = isToggle,
		};
		menuTileEntries.Add(entry);

		btn.Pressed += () =>
		{
			callback?.Invoke();
			if (!isToggle)
				SetMenuExpanded(false);
			else
				UpdateMenuDrawerVisuals();
		};
		menuTileGrid.AddChild(btn);
		return entry;
	}

	void OnMenuPillDragged(Vector2 delta, Vector2 _)
	{
		if (menuTogglePill == null || !GodotObject.IsInstanceValid(menuTogglePill))
			return;
		Rect2 safeRect = GetSafeViewportRect(GetViewport());
		if (!menuPillCustomPositioned)
			menuPillPosition = menuTogglePill.Position;
		menuPillCustomPositioned = true;
		menuPillPosition = OverlayGestureGrip.ClampPositionToSafeRect(
			menuPillPosition + delta,
			menuTogglePill.Size,
			safeRect,
			MenuPillPadding);
		menuTogglePill.Position = menuPillPosition;
		if (menuExpanded && !menuDrawerCustomPositioned)
			ApplyMenuDrawerGeometry();
	}

	void OnMenuDrawerDragged(Vector2 delta, Vector2 _)
	{
		if (menuPanelContainer == null || !GodotObject.IsInstanceValid(menuPanelContainer))
			return;
		Rect2 safeRect = GetSafeViewportRect(GetViewport());
		if (!menuDrawerCustomPositioned)
			menuDrawerPosition = menuPanelContainer.Position;
		menuDrawerCustomPositioned = true;
		menuDrawerPosition = OverlayGestureGrip.ClampPositionToSafeRect(
			menuDrawerPosition + delta,
			menuPanelContainer.Size,
			safeRect,
			MenuPillPadding);
		menuPanelContainer.Position = menuDrawerPosition;
	}

	void OnMenuDrawerResized(Vector2 delta, Vector2 _)
	{
		if (menuPanelContainer == null || !GodotObject.IsInstanceValid(menuPanelContainer))
			return;
		Rect2 safeRect = GetSafeViewportRect(GetViewport());
		if (!menuDrawerCustomSized)
			menuDrawerSize = menuPanelContainer.Size;
		menuDrawerCustomSized = true;
		float maxW = Mathf.Max(MenuDrawerMinWidth, safeRect.Size.X - MenuPillPadding * 2f);
		float maxH = Mathf.Max(MenuDrawerMinHeight, safeRect.Size.Y - MenuPillPadding * 2f);
		menuDrawerSize = new Vector2(
			Mathf.Clamp(menuDrawerSize.X + delta.X, MenuDrawerMinWidth, maxW),
			Mathf.Clamp(menuDrawerSize.Y + delta.Y, MenuDrawerMinHeight, maxH));
		ApplyMenuDrawerGeometry();
	}

	void ResetMenuLayout()
	{
		menuPillCustomPositioned = false;
		menuDrawerCustomPositioned = false;
		menuDrawerCustomSized = false;
		UpdateMenuDrawerLayoutForOrientation();
	}

	Vector2 ComputeDefaultMenuDrawerSize(Rect2 safeRect)
	{
		bool portrait = safeRect.Size.Y > safeRect.Size.X;
		int cols = portrait ? 3 : 4;
		int rows = Mathf.CeilToInt(menuTileEntries.Count / (float)cols);
		float desiredW = cols * MenuTileMinWidth + (cols - 1) * MenuTileSeparation + 24f;
		float desiredH = MenuDrawerHeaderHeight + rows * MenuTileMinHeight + (rows - 1) * MenuTileSeparation + 34f;
		float maxW = Mathf.Max(MenuDrawerMinWidth, safeRect.Size.X - MenuPillPadding * 2f);
		float maxH = Mathf.Max(MenuDrawerMinHeight, safeRect.Size.Y - MenuPillPadding * 2f);
		return new Vector2(
			Mathf.Clamp(desiredW, MenuDrawerMinWidth, maxW),
			Mathf.Clamp(desiredH, MenuDrawerMinHeight, maxH));
	}

	void ApplyMenuPillGeometry()
	{
		if (menuTogglePill == null || !GodotObject.IsInstanceValid(menuTogglePill))
			return;
		Rect2 safeRect = GetSafeViewportRect(GetViewport());
		Vector2 pillSize = menuTogglePill.CustomMinimumSize;
		menuTogglePill.Size = pillSize;
		Vector2 targetPos = menuPillCustomPositioned
			? menuPillPosition
			: new Vector2(safeRect.End.X - pillSize.X - MenuPillPadding, safeRect.Position.Y + MenuPillPadding);
		menuPillPosition = OverlayGestureGrip.ClampPositionToSafeRect(targetPos, pillSize, safeRect, MenuPillPadding);
		menuTogglePill.Position = menuPillPosition;
	}

	void ApplyMenuDrawerGeometry()
	{
		if (menuPanelContainer == null || !GodotObject.IsInstanceValid(menuPanelContainer))
			return;
		Rect2 safeRect = GetSafeViewportRect(GetViewport());
		float maxW = Mathf.Max(MenuDrawerMinWidth, safeRect.Size.X - MenuPillPadding * 2f);
		float maxH = Mathf.Max(MenuDrawerMinHeight, safeRect.Size.Y - MenuPillPadding * 2f);
		Vector2 targetSize = menuDrawerCustomSized
			? new Vector2(
				Mathf.Clamp(menuDrawerSize.X, MenuDrawerMinWidth, maxW),
				Mathf.Clamp(menuDrawerSize.Y, MenuDrawerMinHeight, maxH))
			: ComputeDefaultMenuDrawerSize(safeRect);
		menuDrawerSize = targetSize;
		menuPanelContainer.CustomMinimumSize = Vector2.Zero;
		menuPanelContainer.Size = targetSize;

		if (menuTileGrid != null && GodotObject.IsInstanceValid(menuTileGrid))
		{
			float innerWidth = Mathf.Max(140f, targetSize.X - 24f);
			int cols = Mathf.Clamp((int)((innerWidth + MenuTileSeparation) / (MenuTileMinWidth + MenuTileSeparation)), 2, 6);
			if (menuTileGrid.Columns != cols)
				menuTileGrid.Columns = cols;
		}

		Vector2 targetPos;
		if (menuDrawerCustomPositioned)
		{
			targetPos = menuDrawerPosition;
		}
		else if (menuTogglePill != null && GodotObject.IsInstanceValid(menuTogglePill))
		{
			// Open cleanly beside the menu pill (or below it if there's more room vertically).
			Vector2 pillPos = menuTogglePill.Position;
			Vector2 pillSize = menuTogglePill.Size;
			float spaceLeft = pillPos.X - safeRect.Position.X - MenuPillPadding;
			if (spaceLeft >= targetSize.X + 6f)
				targetPos = new Vector2(pillPos.X - targetSize.X - 8f, pillPos.Y);
			else
				targetPos = new Vector2(pillPos.X + pillSize.X - targetSize.X, pillPos.Y + pillSize.Y + 8f);
		}
		else
		{
			targetPos = new Vector2(safeRect.End.X - targetSize.X - MenuPillPadding, safeRect.Position.Y + MenuPillPadding);
		}

		menuDrawerPosition = OverlayGestureGrip.ClampPositionToSafeRect(targetPos, targetSize, safeRect, MenuPillPadding);
		menuPanelContainer.Position = menuDrawerPosition;
	}

	void OnMenuBackdropGuiInput(InputEvent @event)
	{
		if (!menuExpanded)
			return;
		bool clicked = (@event is InputEventMouseButton mb && mb.Pressed)
			|| (@event is InputEventScreenTouch touch && touch.Pressed);
		if (clicked)
		{
			SetMenuExpanded(false);
			GetViewport().SetInputAsHandled();
		}
	}

	void SetMenuExpanded(bool expanded)
	{
		menuExpanded = expanded;
		if (menuPanelContainer != null && GodotObject.IsInstanceValid(menuPanelContainer))
		{
			if (menuExpanded)
			{
				ApplyMenuPillGeometry();
				ApplyMenuDrawerGeometry();
			}
			menuPanelContainer.Visible = menuExpanded;
		}
		if (menuDismissBackdrop != null && GodotObject.IsInstanceValid(menuDismissBackdrop))
			menuDismissBackdrop.Visible = menuExpanded;
		if (menuExpanded)
			UpdateMenuDrawerVisuals();
	}

	void UpdateMenuDrawerLayoutForOrientation()
	{
		ApplyMenuPillGeometry();
		ApplyMenuDrawerGeometry();
	}

	void UpdateMenuDrawerVisuals()
	{
		SetMenuTileActive(inputTileEntry, inputpad != null && inputpad.IsShow);
		SetMenuTileActive(quickTileEntry, quickButtons != null && quickButtons.IsShow);
		SetMenuTileActive(autoSkipTileEntry, autoClickSkipEnabled);
		SetMenuTileActive(scaleTileEntry, scalepad != null && scalepad.IsShow);
		SetMenuTileActive(mouseTileEntry, VirtualMouse.Active != null && VirtualMouse.Active.IsEnabled);
		if (quickRehomeTileEntry?.Button != null && GodotObject.IsInstanceValid(quickRehomeTileEntry.Button))
		{
			bool active = quickButtons != null && quickButtons.IsShow;
			quickRehomeTileEntry.Button.Disabled = !active;
			quickRehomeTileEntry.Button.Modulate = active ? Colors.White : new Color(1, 1, 1, 0.45f);
		}
	}

	static void SetMenuTileActive(MenuTileEntry entry, bool active)
	{
		if (entry == null || entry.Button == null || !GodotObject.IsInstanceValid(entry.Button))
			return;
		if (entry.Icon != null && GodotObject.IsInstanceValid(entry.Icon))
			entry.Icon.SelfModulate = active ? ActiveSystemButtonColor : NormalSystemButtonColor;
		if (entry.Label != null && GodotObject.IsInstanceValid(entry.Label))
			entry.Label.AddThemeColorOverride("font_color", active ? GEmueraTheme.TextPrimary : GEmueraTheme.TextSecondary);
		Color bg = active ? GEmueraTheme.WithAlpha(GEmueraTheme.Accent, 0.28f) : GEmueraTheme.SurfaceRaised;
		Color border = active ? GEmueraTheme.Accent : GEmueraTheme.Border;
		entry.Button.AddThemeStyleboxOverride("normal", GEmueraTheme.ButtonBox(bg, border, GEmueraTheme.ButtonRadius, active ? 3 : 1));
	}

	void RefreshMenuDrawerTexts()
	{
		for (int i = 0; i < menuTileEntries.Count; i++)
		{
			var entry = menuTileEntries[i];
			if (entry?.Label != null && GodotObject.IsInstanceValid(entry.Label))
				entry.Label.Text = MultiLanguage.Get(entry.LangKey, entry.FallbackText);
		}
		if (menuDrawerTitleLabel != null && GodotObject.IsInstanceValid(menuDrawerTitleLabel))
			menuDrawerTitleLabel.Text = "⋮⋮  " + MultiLanguage.Get("EmueraContent.MenuTitle", "Menu");
		if (menuDrawerResetButton != null && GodotObject.IsInstanceValid(menuDrawerResetButton))
			menuDrawerResetButton.TooltipText = MultiLanguage.Get("Overlay.ResetLayout", "Reset position & size");
		if (menuDrawerCloseButton != null && GodotObject.IsInstanceValid(menuDrawerCloseButton))
			menuDrawerCloseButton.TooltipText = MultiLanguage.Get("QuickButtons.Close", "Close");
		if (menuToggleGrip != null && GodotObject.IsInstanceValid(menuToggleGrip))
			menuToggleGrip.TooltipText = MultiLanguage.Get("EmueraContent.MenuPillHint", "Tap to open menu, drag to move");
	}

	void StyleInProcessPill()
	{
		if (inProcessLabel == null || !GodotObject.IsInstanceValid(inProcessLabel))
			return;
		inProcessLabel.AnchorLeft = 0.5f;
		inProcessLabel.AnchorRight = 0.5f;
		inProcessLabel.AnchorTop = 0;
		inProcessLabel.AnchorBottom = 0;
		inProcessLabel.GrowHorizontal = GrowDirection.Both;
		inProcessLabel.OffsetLeft = -90;
		inProcessLabel.OffsetRight = 90;
		inProcessLabel.OffsetTop = 10;
		inProcessLabel.OffsetBottom = 38;
		inProcessLabel.AddThemeFontSizeOverride("font_size", 13);
		inProcessLabel.AddThemeColorOverride("font_color", GEmueraTheme.TextPrimary);
		var pillStyle = GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.SurfaceRaised, 0.90f),
			GEmueraTheme.BorderStrong,
			14,
			1,
			6,
			new Vector2(0, 2),
			14, 14, 4, 4);
		inProcessLabel.AddThemeStyleboxOverride("normal", pillStyle);
	}

	// Hierarchical Android Back button handling: dismiss open dialogs/menus/tool panels
	// one layer at a time before asking to exit the game.
	void HandleAndroidBackPressed()
	{
		if (msgBox != null && msgBox.Visible)
		{
			OnMsgCancel();
			return;
		}
		if (optionWindow != null && optionWindow.IsShow)
		{
			optionWindow.HidePopup();
			return;
		}
		if (menuExpanded)
		{
			SetMenuExpanded(false);
			return;
		}
		if (inputpad != null && inputpad.IsShow)
		{
			inputpad.HidePad();
			UpdateSystemButtonVisuals();
			return;
		}
		if (scalepad != null && scalepad.IsShow)
		{
			scalepad.HidePad();
			UpdateSystemButtonVisuals();
			return;
		}
		if (quickButtons != null && quickButtons.IsShow)
		{
			ClearQuickAutoHiddenState();
			quickButtons.HidePad();
			UpdateSystemButtonVisuals();
			return;
		}
		RequestExitWithConfirmation();
	}
}
