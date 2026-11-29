using Godot;
using System;
using System.Collections.Generic;

// Redesigned in-game system menu drawer, tap-outside backdrop scrim, labeled icon tiles,
// sleek "Processing..." pill badge, and hierarchical Android Back handling.
public partial class EmueraContent : Control
{
	ColorRect menuDismissBackdrop;
	GridContainer menuTileGrid;
	readonly List<MenuTileEntry> menuTileEntries = new();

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

		menuRoot = new BoxContainer();
		menuRoot.Vertical = false;
		menuRoot.AnchorLeft = 1;
		menuRoot.AnchorTop = 0;
		menuRoot.AnchorRight = 1;
		menuRoot.AnchorBottom = 0;
		menuRoot.GrowHorizontal = GrowDirection.Begin;
		menuRoot.GrowVertical = GrowDirection.End;
		menuRoot.OffsetRight = -4;
		menuRoot.OffsetTop = 4;
		menuRoot.MouseFilter = MouseFilterEnum.Pass;
		menuRoot.AddThemeConstantOverride("separation", 6);
		menuLayer.AddChild(menuRoot);

		var menuPanel = new PanelContainer();
		menuPanelContainer = menuPanel;
		menuPanel.MouseFilter = MouseFilterEnum.Stop;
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
		menuRoot.AddChild(menuPanel);

		menuTileGrid = new GridContainer();
		menuTileGrid.Columns = 4;
		menuTileGrid.AddThemeConstantOverride("h_separation", 6);
		menuTileGrid.AddThemeConstantOverride("v_separation", 6);
		menuPanel.AddChild(menuTileGrid);

		// Keep menuExpandedBar non-null for legacy orientation helper compatibility.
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

		AddMenuTile("res://assets/icons/menu_save_log.svg", "EmueraContent.SaveLog", "Save Log", OnSaveLogPressed, isToggle: false);
		AddMenuTile("res://assets/icons/Title.svg", "EmueraContent.GotoTitle", "Title", OnGotoTitlePressed, isToggle: false);
		AddMenuTile("res://assets/icons/restart.svg", "EmueraContent.Restart", "Reload", OnRestartPressed, isToggle: false);
		AddMenuTile("res://assets/icons/return.svg", "EmueraContent.Back", "Launcher", OnBackPressed, isToggle: false);
		AddMenuTile("res://assets/icons/exit.svg", "EmueraContent.Exit", "Exit", OnExitPressed, isToggle: false);

		// Collapsed menu toggle pill at the top-right corner: clean dark surface so
		// it remains legible on both bright and dark Era backgrounds.
		var togglePill = new PanelContainer();
		togglePill.MouseFilter = MouseFilterEnum.Pass;
		togglePill.SizeFlagsVertical = SizeFlags.ShrinkBegin;
		var pillStyle = GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.SurfaceRaised, 0.88f),
			GEmueraTheme.BorderStrong,
			GEmueraTheme.CardRadius,
			1,
			8,
			new Vector2(0, 2),
			2, 2, 2, 2);
		togglePill.AddThemeStyleboxOverride("panel", pillStyle);
		menuRoot.AddChild(togglePill);

		var menuToggleBtn = new TextureButton();
		menuToggleButton = menuToggleBtn;
		menuToggleBtn.CustomMinimumSize = new Vector2(SystemButtonTouchSize, SystemButtonTouchSize);
		menuToggleBtn.StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered;
		menuToggleBtn.MouseFilter = MouseFilterEnum.Stop;
		if (ResourceLoader.Exists("res://assets/icons/menu.svg"))
			menuToggleBtn.TextureNormal = ResourceLoader.Load<Texture2D>("res://assets/icons/menu.svg");
		WireSystemButton(menuToggleBtn, OnMenuTogglePressed);
		togglePill.AddChild(menuToggleBtn);
	}

	MenuTileEntry AddMenuTile(string iconPath, string langKey, string fallbackText, Action callback, bool isToggle)
	{
		var btn = new Button();
		btn.FocusMode = FocusModeEnum.None;
		btn.CustomMinimumSize = new Vector2(76, 58);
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
			menuPanelContainer.Visible = menuExpanded;
		if (menuDismissBackdrop != null && GodotObject.IsInstanceValid(menuDismissBackdrop))
			menuDismissBackdrop.Visible = menuExpanded;
		if (menuExpanded)
			UpdateMenuDrawerVisuals();
	}

	void UpdateMenuDrawerLayoutForOrientation()
	{
		if (menuTileGrid == null || menuRoot == null || menuPanelContainer == null)
			return;
		bool portrait = Size.X > 0 && Size.X < Size.Y;
		menuTileGrid.Columns = portrait ? 3 : 4;
		menuRoot.Vertical = portrait;
		menuRoot.GrowHorizontal = GrowDirection.Begin;
		menuRoot.GrowVertical = GrowDirection.End;
		menuPanelContainer.SizeFlagsHorizontal = portrait ? SizeFlags.ShrinkEnd : SizeFlags.ShrinkBegin;
		menuPanelContainer.SizeFlagsVertical = SizeFlags.ShrinkBegin;

		if (menuToggleButton != null && GodotObject.IsInstanceValid(menuToggleButton))
		{
			var toggleHost = menuToggleButton.GetParent() as Control ?? (Control)menuToggleButton;
			int target = portrait ? 0 : menuRoot.GetChildCount() - 1;
			if (toggleHost.GetParent() == menuRoot && toggleHost.GetIndex() != target)
				menuRoot.MoveChild(toggleHost, target);
		}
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
			bool active = IsQuickFloatingOverlayActive;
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
