using Godot;
using System;
using System.Collections.Generic;
using System.IO;

// Responsive modern launcher layout (landscape-first two-pane + adaptive portrait),
// live game search filter, header language/refresh controls, and selected-game detail card.
public partial class FirstWindow
{
	BoxContainer launcherBodyBox;
	BoxContainer tabRailContainer;
	Control tabRailSpacer;
	BoxContainer gamesSplitBox;
	VBoxContainer gamesListPane;
	PanelContainer gameDetailCard;
	LineEdit gameSearchEdit;
	Label detailGameTitleLabel;
	Label detailGamePathLabel;
	Label detailRouteBadgeLabel;
	Label detailPacksBadgeLabel;
	Button detailCompatShortcutButton;
	CheckButton detailLandscapeLockToggle;
	Label headerTitleLabel;
	Button headerRefreshButton;
	OptionButton headerLanguageOption;
	OptionButton headerUiScaleOption;
	Button headerRotateButton;
	Label gamesCountLabel;
	MenuButton launchOptions;
	internal static bool BypassOnce;
	internal static bool ReadBattery(string file, string path) => !DisabledRoots(file).Contains(path.TrimEnd('/'));
	static HashSet<string> DisabledRoots(string file) => File.Exists(file)
		? System.Text.Json.JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(file)) ?? new()
		: new();
	static void WriteBattery(string file, string path, bool enabled)
	{
		var roots = DisabledRoots(file);
		if (enabled) roots.Remove(path.TrimEnd('/')); else roots.Add(path.TrimEnd('/'));
		File.WriteAllText(file + ".tmp", System.Text.Json.JsonSerializer.Serialize(roots));
		File.Move(file + ".tmp", file, true);
	}
	internal static bool AllowAdaptive(string file, string path, bool bypass) => !bypass && !string.IsNullOrEmpty(path) && ReadBattery(file, path);
	static string BatteryFile => ProjectSettings.GlobalizePath("user://battery-games.json");
	internal static bool AdaptiveForLaunch(string path)
	{
		bool bypass = BypassOnce;
		BypassOnce = false;
		try { return AllowAdaptive(BatteryFile, path, bypass); }
		catch (Exception) { return false; }
	}
	static string NamesFile => ProjectSettings.GlobalizePath("user://library-names.json");
	Dictionary<string,string> libraryNames = new();
	OptionButton libraryOrder;
	string LibraryTitle(LauncherGameEntry game) => libraryNames.TryGetValue(game.GameRoot, out var alias) ? alias : game.DisplayName;

	void EditLibraryTitle(LauncherGameEntry game)
	{
		var dialog = new ConfirmationDialog { Title = MultiLanguage.Get("Library.Rename", "Edit display name") };
		var field = new LineEdit { Text = LibraryTitle(game), PlaceholderText = game.DisplayName, MaxLength = 100, ClearButtonEnabled = true, CustomMinimumSize = new Vector2(240,48) };
		dialog.AddChild(field);
		AddChild(dialog);
		dialog.Confirmed += () =>
		{
			try { libraryNames = SaveAlias(NamesFile, game.GameRoot, game.DisplayName, field.Text); }
			catch (Exception)
			{
				statusLabel.Text = MultiLanguage.Get("Library.NameError", "Could not save display name.");
			}
			RebuildVisibleGameListFromFilter(game.GameRoot);
		};
		dialog.VisibilityChanged += () => { if (!dialog.Visible) dialog.QueueFree(); };
		dialog.PopupCentered();
		field.GrabFocus();
		field.SelectAll();
	}
	Button allGames, favoritesOnly, markFavorite, recentTab;
	const string HistoryFile = "user://library-recent.cfg";
	readonly List<string> recentRoots = ReadRecent();
	static List<string> ReadRecent()
	{
		using var cfg = new ConfigFile();
		if (cfg.Load(HistoryFile) == Error.Ok && cfg.HasSectionKey("library", "recent"))
			return new List<string>(cfg.GetValue("library", "recent").AsStringArray());
		return new List<string>();
	}
	internal static void RecordRecent(string path)
	{
		if (string.IsNullOrWhiteSpace(path)) return;
		var roots = ReadRecent();
		PromoteRecent(roots, path);
		using var cfg = new ConfigFile();
		cfg.SetValue("library", "recent", roots.ToArray());
		if (cfg.Save(HistoryFile) != Error.Ok) GD.PushWarning("Could not save launch history");
	}
	const string FavoriteFile = "user://library-stars.cfg";
	readonly HashSet<string> stars = new(StringComparer.Ordinal);

	void ToggleStar()
	{
		if (!TryGetSelectedGameEntry(out var entry)) return;
		var next = new HashSet<string>(stars, StringComparer.Ordinal);
		if (!next.Add(entry.GameRoot)) next.Remove(entry.GameRoot);
		using var cfg = new ConfigFile();
		cfg.SetValue("library", "roots", new List<string>(next).ToArray());
		if (cfg.Save(FavoriteFile) != Error.Ok)
		{
			statusLabel.Text = MultiLanguage.Get("FirstWindow.StarError", "Could not save favorites.");
			return;
		}
		stars.Clear();
		stars.UnionWith(next);
		RebuildVisibleGameListFromFilter(entry.GameRoot);
	}

	readonly List<LauncherGameEntry> allScannedGameEntries = new();
	bool lastLauncherPortraitMode = false;
	bool launcherPortraitInitialized = false;

	static readonly (string Code, string Display)[] LauncherLanguageOptions =
	{
		("en_us", "English"),
		("zh_cn", "中文"),
		("jp", "日本語"),
	};

	Control CreateHeaderLanguageOption()
	{
		var option = new OptionButton();
		option.CustomMinimumSize = new Vector2(104, 40);
		option.TooltipText = MultiLanguage.Get("FirstWindow.LanguageHint", "Switch interface language");
		for (int i = 0; i < LauncherLanguageOptions.Length; i++)
			option.AddItem(LauncherLanguageOptions[i].Display, i);

		SyncHeaderLanguageSelection(option);
		option.ItemSelected += index =>
		{
			if (index < 0 || index >= LauncherLanguageOptions.Length)
				return;
			MultiLanguage.Load(LauncherLanguageOptions[index].Code);
		};
		headerLanguageOption = option;
		return option;
	}

	static void SyncHeaderLanguageSelection(OptionButton option)
	{
		if (option == null || !GodotObject.IsInstanceValid(option))
			return;
		string current = MultiLanguage.CurrentLanguage;
		int selected = 0;
		for (int i = 0; i < LauncherLanguageOptions.Length; i++)
		{
			if (string.Equals(LauncherLanguageOptions[i].Code, current, StringComparison.OrdinalIgnoreCase))
			{
				selected = i;
				break;
			}
		}
		option.Select(selected);
	}

	Control CreateModernGameContent()
	{
		gamesSplitBox = new BoxContainer();
		gamesSplitBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		gamesSplitBox.SizeFlagsVertical = SizeFlags.ExpandFill;
		gamesSplitBox.AddThemeConstantOverride("separation", 12);

		// Left pane (landscape) / Top pane (portrait): search + game list + browse actions.
		gamesListPane = new VBoxContainer();
		gamesListPane.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		gamesListPane.SizeFlagsVertical = SizeFlags.ExpandFill;
		gamesListPane.SizeFlagsStretchRatio = 1.45f;
		gamesListPane.AddThemeConstantOverride("separation", 8);
		gamesSplitBox.AddChild(gamesListPane);

		var searchRow = new HBoxContainer();
		searchRow.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		searchRow.AddThemeConstantOverride("separation", 8);
		gamesListPane.AddChild(searchRow);

		gameSearchEdit = new LineEdit();
		gameSearchEdit.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		gameSearchEdit.CustomMinimumSize = new Vector2(0, 48);
		gameSearchEdit.PlaceholderText = MultiLanguage.Get("FirstWindow.SearchPlaceholder", "Filter games...");
		gameSearchEdit.ClearButtonEnabled = true;
		gameSearchEdit.AddThemeFontSizeOverride("font_size", 15);
		gameSearchEdit.TextChanged += OnGameSearchTextChanged;
		searchRow.AddChild(gameSearchEdit);

		gamesCountLabel = new Label();
		gamesCountLabel.VerticalAlignment = VerticalAlignment.Center;
		gamesCountLabel.AddThemeFontSizeOverride("font_size", 13);
		gamesCountLabel.AddThemeColorOverride("font_color", GEmueraTheme.TextDim);
		searchRow.AddChild(gamesCountLabel);
		try { libraryNames = LoadAliases(NamesFile); } catch (Exception) { GD.PushWarning("Unable to read display names"); }
		libraryOrder = new OptionButton { CustomMinimumSize = new Vector2(84,48), FitToLongestItem = false };
		libraryOrder.AddItem(MultiLanguage.Get("Library.Sort", "Sort"));
		libraryOrder.AddItem("A → Z");
		libraryOrder.AddItem("Z → A");
		libraryOrder.ItemSelected += _ => OnGameSearchTextChanged(gameSearchEdit.Text);
		searchRow.AddChild(libraryOrder);
		var filters = new HBoxContainer();
		var group = new ButtonGroup();
		allGames = new Button { Text = MultiLanguage.Get("FirstWindow.AllGames", "All games"), ToggleMode = true, ButtonGroup = group, ButtonPressed = true };
		favoritesOnly = new Button { Text = MultiLanguage.Get("FirstWindow.Favorites", "Favorites"), ToggleMode = true, ButtonGroup = group };
		recentTab = new Button { Text = MultiLanguage.Get("Library.Recent", "Recent"), ToggleMode = true, ButtonGroup = group };
		foreach (var tab in new[] { allGames, recentTab, favoritesOnly })
		{
			tab.CustomMinimumSize = new Vector2(0, 48);
			tab.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			tab.AddThemeStyleboxOverride("pressed", GEmueraTheme.SurfaceStyle(GEmueraTheme.SurfaceRaised, GEmueraTheme.Accent, 10, 2, 0, null, 6, 6, 4, 4));
			tab.AddThemeColorOverride("font_pressed_color", GEmueraTheme.Accent);
			tab.Pressed += () => OnGameSearchTextChanged(gameSearchEdit.Text);
			filters.AddChild(tab);
		}
		gamesListPane.AddChild(filters);

		gameList = new ItemList();
		gameList.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		gameList.SizeFlagsVertical = SizeFlags.ExpandFill;
		gameList.CustomMinimumSize = new Vector2(0, 140);
		gameList.AddThemeFontSizeOverride("font_size", 18);
		gameList.AddThemeConstantOverride("v_separation", 10);
		gameList.AddThemeConstantOverride("line_separation", 6);
		GEmueraTheme.ApplyItemList(gameList);
		ApplyWideVerticalScrollbar(gameList.GetVScrollBar());
		gameList.ItemSelected += OnGameSelected;
		gameList.ItemActivated += OnGameActivated;
		gamesListPane.AddChild(gameList);
		using (var savedStars = new ConfigFile())
		{
			if (savedStars.Load(FavoriteFile) == Error.Ok && savedStars.HasSectionKey("library", "roots"))
				stars.UnionWith(savedStars.GetValue("library", "roots").AsStringArray());
		}

		gamesListPane.AddChild(CreateGameBrowseControls());

		// Right pane (landscape) / Bottom card (portrait): selected game details + Play CTA.
		gameDetailCard = CreatePanel(GEmueraTheme.SurfaceRaised, GEmueraTheme.BorderStrong, false);
		gameDetailCard.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		gameDetailCard.SizeFlagsVertical = SizeFlags.ExpandFill;
		gameDetailCard.SizeFlagsStretchRatio = 1.0f;
		gamesSplitBox.AddChild(gameDetailCard);

		var detailMargin = new MarginContainer();
		detailMargin.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		detailMargin.SizeFlagsVertical = SizeFlags.ExpandFill;
		detailMargin.AddThemeConstantOverride("margin_left", 14);
		detailMargin.AddThemeConstantOverride("margin_top", 14);
		detailMargin.AddThemeConstantOverride("margin_right", 14);
		detailMargin.AddThemeConstantOverride("margin_bottom", 14);
		gameDetailCard.AddChild(detailMargin);

		var detailBox = new VBoxContainer();
		detailBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		detailBox.SizeFlagsVertical = SizeFlags.ExpandFill;
		detailBox.AddThemeConstantOverride("separation", 10);
		detailMargin.AddChild(detailBox);

		detailGameTitleLabel = new Label();
		detailGameTitleLabel.Text = MultiLanguage.Get("FirstWindow.SelectGamePrompt", "Select a game");
		detailGameTitleLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		detailGameTitleLabel.AddThemeFontSizeOverride("font_size", 20);
		detailGameTitleLabel.AddThemeColorOverride("font_color", GEmueraTheme.TextPrimary);
		detailBox.AddChild(detailGameTitleLabel);

		detailGamePathLabel = new Label();
		detailGamePathLabel.Text = "";
		detailGamePathLabel.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
		detailGamePathLabel.AddThemeFontSizeOverride("font_size", 12);
		detailGamePathLabel.AddThemeColorOverride("font_color", GEmueraTheme.TextDim);
		detailBox.AddChild(detailGamePathLabel);

		var badgeRow = new HFlowContainer();
		badgeRow.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		badgeRow.AddThemeConstantOverride("h_separation", 8);
		badgeRow.AddThemeConstantOverride("v_separation", 6);
		detailBox.AddChild(badgeRow);

		detailRouteBadgeLabel = CreateInfoChip("");
		detailRouteBadgeLabel.Visible = false;
		badgeRow.AddChild(detailRouteBadgeLabel);

		detailPacksBadgeLabel = CreateInfoChip("");
		detailPacksBadgeLabel.Visible = false;
		badgeRow.AddChild(detailPacksBadgeLabel);

		markFavorite = new Button { CustomMinimumSize = new Vector2(0, 48), Disabled = true };
		markFavorite.Pressed += ToggleStar;
		detailBox.AddChild(markFavorite);
		detailCompatShortcutButton = new Button();
		detailCompatShortcutButton.Text = MultiLanguage.Get("FirstWindow.AdjustCompatShortcut", "Compatibility & Packs ->");
		detailCompatShortcutButton.CustomMinimumSize = new Vector2(0, 42);
		detailCompatShortcutButton.AddThemeFontSizeOverride("font_size", 14);
		GEmueraTheme.ApplyButton(detailCompatShortcutButton, GEmueraTheme.Surface, GEmueraTheme.Border);
		detailCompatShortcutButton.Pressed += () => SelectLauncherTab(LauncherTab.Compat);
		detailBox.AddChild(detailCompatShortcutButton);

		if (OS.GetName() == "Android")
		{
			detailLandscapeLockToggle = new CheckButton();
			detailLandscapeLockToggle.Text = MultiLanguage.Get("OptionWindow.LockLandscape", "Lock Landscape");
			detailLandscapeLockToggle.ButtonPressed = ScreenOrientationSettings.LockLandscape;
			detailLandscapeLockToggle.CustomMinimumSize = new Vector2(0, 42);
			detailLandscapeLockToggle.AddThemeFontSizeOverride("font_size", 14);
			detailLandscapeLockToggle.Toggled += enabled =>
			{
				ScreenOrientationSettings.LockLandscape = enabled;
				if (!enabled)
					AndroidWindowOrientationController.FollowDeviceOrientation = true;
			};
			detailBox.AddChild(detailLandscapeLockToggle);
		}

		var detailSpacer = new Control();
		detailSpacer.SizeFlagsVertical = SizeFlags.ExpandFill;
		detailBox.AddChild(detailSpacer);

		startButton = new Button();
		startButton.Text = MultiLanguage.Get("FirstWindow.Start", "Start");
		startButton.Disabled = true;
		startButton.CustomMinimumSize = new Vector2(0, 56);
		startButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		startButton.AddThemeFontSizeOverride("font_size", 19);
		GEmueraTheme.ApplyAccentButton(startButton);
		startButton.Pressed += OnStartPressed;
		var playRow = new HBoxContainer();
		detailBox.AddChild(playRow);
		playRow.AddChild(startButton);
		launchOptions = new MenuButton { Text = "•••", Disabled = true, CustomMinimumSize = new Vector2(56,56) };
		playRow.AddChild(launchOptions);
		var options = launchOptions.GetPopup();
		options.AboutToPopup += () =>
		{
			options.Clear();
			if (!TryGetSelectedGameEntry(out var game)) return;
			options.AddCheckItem(MultiLanguage.Get("Library.Power", "Adaptive battery saving"), 0);
			options.AddItem(MultiLanguage.Get("Library.Plain", "Launch without enhancements"), 1);
			options.AddItem(MultiLanguage.Get("Library.Rename", "Edit display name"), 2);
			try { options.SetItemChecked(0, ReadBattery(BatteryFile, game.GameRoot)); }
			catch (Exception) { options.SetItemDisabled(0,true); statusLabel.Text = MultiLanguage.Get("Library.PowerError", "Cannot access preferences."); }
		};
		options.IdPressed += id =>
		{
			if (!TryGetSelectedGameEntry(out var game)) return;
			if (id == 2) { EditLibraryTitle(game); return; }
			if (id == 1) { LaunchGameEntry(game, true); return; }
			try { WriteBattery(BatteryFile, game.GameRoot, !options.IsItemChecked(0)); }
			catch (Exception) { statusLabel.Text = MultiLanguage.Get("Library.PowerError", "Cannot access preferences."); }
		};

		return gamesSplitBox;
	}

	static Label CreateInfoChip(string text)
	{
		var label = new Label();
		label.Text = text;
		label.AddThemeFontSizeOverride("font_size", 12);
		label.AddThemeColorOverride("font_color", GEmueraTheme.TextSecondary);
		var chipStyle = GEmueraTheme.SurfaceStyle(
			GEmueraTheme.WithAlpha(GEmueraTheme.Accent, 0.16f),
			GEmueraTheme.WithAlpha(GEmueraTheme.Accent, 0.45f),
			GEmueraTheme.SmallRadius,
			1,
			0,
			null,
			8, 8, 4, 4);
		label.AddThemeStyleboxOverride("normal", chipStyle);
		return label;
	}

	void UpdateSelectedGameDetailCard(LauncherGameEntry entry)
	{
		if (detailGameTitleLabel == null || !GodotObject.IsInstanceValid(detailGameTitleLabel))
			return;

		if (markFavorite == null || !GodotObject.IsInstanceValid(markFavorite)) return;
		launchOptions.Disabled = markFavorite.Disabled = entry == null;
		markFavorite.Text = entry != null && stars.Contains(entry.GameRoot)
			? MultiLanguage.Get("FirstWindow.Unstar", "Remove from favorites")
			: MultiLanguage.Get("FirstWindow.Star", "Add to favorites");
		if (entry == null)
		{
			detailGameTitleLabel.Text = MultiLanguage.Get("FirstWindow.SelectGamePrompt", "Select a game");
			detailGamePathLabel.Text = MultiLanguage.Get("FirstWindow.SelectGameHint",
				"Pick a game from the list or tap Browse to add a folder.");
			detailRouteBadgeLabel.Visible = false;
			detailPacksBadgeLabel.Visible = false;
			return;
		}

		detailGameTitleLabel.Text = LibraryTitle(entry);
		detailGamePathLabel.Text = entry.GameRoot;

		string effectiveProfile = GetSelectedCoreProfileName(entry);
		detailRouteBadgeLabel.Text = string.Format(
			MultiLanguage.Get("FirstWindow.DetailEngineBadge", "Engine: {0}"),
			effectiveProfile);
		detailRouteBadgeLabel.Visible = true;

		int packCount = GetSelectedCompatPackCount();
		detailPacksBadgeLabel.Text = packCount > 0
			? string.Format(MultiLanguage.Get("FirstWindow.DetailPacksActive", "Packs: {0} active"), packCount)
			: MultiLanguage.Get("FirstWindow.DetailPacksDefault", "Packs: Default");
		detailPacksBadgeLabel.Visible = true;
	}

	void ApplyResponsiveLauncherLayout()
	{
		var viewport = GetViewport();
		if (viewport == null || !IsInsideTree())
			return;
		Vector2 viewSize = viewport.GetVisibleRect().Size;
		bool isPortrait = viewSize.X < 680 || viewSize.Y > viewSize.X * 1.05f;
		if (launcherPortraitInitialized && isPortrait == lastLauncherPortraitMode)
			return;
		launcherPortraitInitialized = true;
		lastLauncherPortraitMode = isPortrait;

		if (launcherBodyBox != null)
			launcherBodyBox.Vertical = isPortrait;
		if (tabRailContainer != null)
		{
			tabRailContainer.Vertical = !isPortrait;
			tabRailContainer.CustomMinimumSize = isPortrait ? new Vector2(0, 46) : new Vector2(124, 0);
			tabRailContainer.SizeFlagsHorizontal = isPortrait ? SizeFlags.ExpandFill : SizeFlags.ShrinkBegin;
			tabRailContainer.SizeFlagsVertical = isPortrait ? SizeFlags.ShrinkBegin : SizeFlags.ExpandFill;
		}
		if (tabRailSpacer != null)
			tabRailSpacer.Visible = !isPortrait;

		Button[] tabButtons = { gameTabButton, compatTabButton, diagnosticsTabButton, manualTabButton };
		foreach (var btn in tabButtons)
		{
			if (btn == null) continue;
			btn.CustomMinimumSize = isPortrait ? new Vector2(52, 48) : new Vector2(136, 52);
			btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			btn.ClipText = isPortrait;
			btn.AddThemeFontSizeOverride("font_size", isPortrait ? 14 : 16);
		}

		if (gamesSplitBox != null)
			gamesSplitBox.Vertical = isPortrait;
		if (gameDetailCard != null)
		{
			gameDetailCard.SizeFlagsVertical = isPortrait ? SizeFlags.ShrinkEnd : SizeFlags.ExpandFill;
			gameDetailCard.SizeFlagsStretchRatio = isPortrait ? 0.0f : 1.0f;
		}
		if (gamesListPane != null)
			gamesListPane.SizeFlagsStretchRatio = isPortrait ? 1.0f : 1.45f;
	}

	static void PromoteRecent(List<string> roots, string path)
	{
		roots.RemoveAll(x => x == path);
		roots.Insert(0, path);
		if (roots.Count > 12) roots.RemoveRange(12, roots.Count - 12);
	}

	static Dictionary<string,string> LoadAliases(string file) => File.Exists(file)
		? System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(file)) ?? new()
		: new();
	static Dictionary<string,string> SaveAlias(string file, string path, string original, string input)
	{
		var names = LoadAliases(file);
		string title = input.Trim();
		if (title.Length == 0 || title == original) names.Remove(path);
		else names[path] = title;
		File.WriteAllText(file + ".tmp", System.Text.Json.JsonSerializer.Serialize(names));
		File.Move(file + ".tmp", file, true);
		return names;
	}
	static int CompareLibrary(string a, string b, string pathA, string pathB, bool reverse)
	{
		int order = reverse ? StringComparer.OrdinalIgnoreCase.Compare(b,a) : StringComparer.OrdinalIgnoreCase.Compare(a,b);
		return order == 0 ? StringComparer.Ordinal.Compare(pathA,pathB) : order;
	}
	static bool LibraryMatch(string title, string path, string query, bool onlyStars, bool starred)
	{
		return (!onlyStars || starred) && (title.Contains(query, StringComparison.OrdinalIgnoreCase)
			|| path.Contains(query, StringComparison.OrdinalIgnoreCase));
	}

	void OnGameSearchTextChanged(string query)
	{
		string selectedPath = TryGetSelectedGameEntry(out var current) ? current.GameRoot : LoadLastGamePath();
		RebuildVisibleGameListFromFilter(selectedPath);
	}

	void RebuildVisibleGameListFromFilter(string preferredPath)
	{
		string filter = gameSearchEdit != null ? (gameSearchEdit.Text ?? "").Trim() : "";
		gameList.Clear();
		gameEntries.Clear();
		startButton.Disabled = true;

		var filtered = new List<LauncherGameEntry>();
		foreach (var entry in allScannedGameEntries)
		{
			if (recentTab.ButtonPressed && !recentRoots.Contains(entry.GameRoot)) continue;
			if (LibraryMatch(LibraryTitle(entry) + " " + entry.DisplayName, entry.GameRoot, filter, favoritesOnly.ButtonPressed, stars.Contains(entry.GameRoot)))
			{
				filtered.Add(entry);
			}
		}

		libraryOrder.Disabled = recentTab.ButtonPressed;
		if (!recentTab.ButtonPressed && libraryOrder.Selected > 0)
		{
			var titles = new Dictionary<LauncherGameEntry,string>();
			foreach (var game in filtered) titles[game] = LibraryTitle(game);
			filtered.Sort((a,b) => CompareLibrary(titles[a], titles[b], a.GameRoot, b.GameRoot, libraryOrder.Selected == 2));
		}
		if (recentTab.ButtonPressed) filtered.Sort((a,b) => recentRoots.IndexOf(a.GameRoot).CompareTo(recentRoots.IndexOf(b.GameRoot)));
		var duplicateDisplayNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		foreach (LauncherGameEntry entry in filtered)
		{
			duplicateDisplayNames.TryGetValue(LibraryTitle(entry), out int count);
			duplicateDisplayNames[LibraryTitle(entry)] = count + 1;
		}

		foreach (LauncherGameEntry entry in filtered)
		{
			string label = duplicateDisplayNames[LibraryTitle(entry)] > 1
				? $"{LibraryTitle(entry)} ({GetEntryRouteDescription(entry)})"
				: LibraryTitle(entry);
			gameList.AddItem(stars.Contains(entry.GameRoot) ? "★  " + label : label);
			gameEntries.Add(entry);
			if (PathsEqual(entry.GameRoot, preferredPath))
			{
				gameList.Select(gameList.ItemCount - 1);
				startButton.Disabled = false;
			}
		}

		if (gamesCountLabel != null)
		{
			gamesCountLabel.Text = allScannedGameEntries.Count > 0
				? (filtered.Count == allScannedGameEntries.Count
					? $"{filtered.Count}"
					: $"{filtered.Count}/{allScannedGameEntries.Count}")
				: "";
		}

		if (gameList.ItemCount == 0 && allScannedGameEntries.Count > 0 && (recentTab.ButtonPressed || favoritesOnly.ButtonPressed || filter.Length > 0))
		{
			gameList.AddItem(recentTab.ButtonPressed && filter.Length == 0 ? MultiLanguage.Get("Library.NoRecent", "No recent games") : filter.Length == 0 ? MultiLanguage.Get("FirstWindow.EmptyStars", "No favorites yet") : MultiLanguage.Get("FirstWindow.NoSearchMatch", "No matching games"));
			gameList.SetItemDisabled(0, true);
		}
		else if (gameList.ItemCount > 0 && gameList.GetSelectedItems().Length == 0)
		{
			gameList.Select(0);
			startButton.Disabled = false;
		}

		if (TryGetSelectedGameEntry(out LauncherGameEntry selected))
		{
			LoadCompatPackEditForGame(selected);
			UpdateSelectedGameDetailCard(selected);
		}
		else
		{
			SetCompatPackControlsEnabled(false);
			UpdateSelectedGameDetailCard(null);
		}
		UpdateRemoveManualGameButtonState();
	}

	void OnLauncherLanguageChanged()
	{
		if (!IsInsideTree() || IsQueuedForDeletion())
			return;
		if (headerTitleLabel != null && GodotObject.IsInstanceValid(headerTitleLabel))
			headerTitleLabel.Text = MultiLanguage.Get("FirstWindow.Title", "gEmuera");
		if (headerRefreshButton != null && GodotObject.IsInstanceValid(headerRefreshButton))
			headerRefreshButton.TooltipText = MultiLanguage.Get("FirstWindow.RefreshGames", "Rescan game folders");
		if (headerUiScaleOption != null && GodotObject.IsInstanceValid(headerUiScaleOption))
		{
			int percent = Mathf.RoundToInt(UiScaleHelper.current * 100);
			headerUiScaleOption.Text = MultiLanguage.Get("FirstWindow.UiScale", "UI") + " " + percent + "%";
		}
		if (headerRotateButton != null && GodotObject.IsInstanceValid(headerRotateButton))
			headerRotateButton.Text = MultiLanguage.Get("FirstWindow.Rotate", "Rotate");
		SyncHeaderLanguageSelection(headerLanguageOption);
		if (libraryOrder != null) libraryOrder.SetItemText(0, MultiLanguage.Get("Library.Sort", "Sort"));
		if (recentTab != null) recentTab.Text = MultiLanguage.Get("Library.Recent", "Recent");
		if (allGames != null) allGames.Text = MultiLanguage.Get("FirstWindow.AllGames", "All games");
		if (favoritesOnly != null) favoritesOnly.Text = MultiLanguage.Get("FirstWindow.Favorites", "Favorites");

		if (gameTabButton != null) gameTabButton.Text = MultiLanguage.Get("FirstWindow.GameTab", "Games");
		if (compatTabButton != null) compatTabButton.Text = MultiLanguage.Get("FirstWindow.CompatTab", "Compat");
		if (diagnosticsTabButton != null) diagnosticsTabButton.Text = MultiLanguage.Get("FirstWindow.DebugLogButton", "Debug / Logs");
		if (manualTabButton != null) manualTabButton.Text = MultiLanguage.Get("FirstWindow.ManualButton", "Manual");
		if (startButton != null) startButton.Text = MultiLanguage.Get("FirstWindow.Start", "Start");
		if (gameSearchEdit != null) gameSearchEdit.PlaceholderText = MultiLanguage.Get("FirstWindow.SearchPlaceholder", "Search by title or folder");
		if (markFavorite != null && TryGetSelectedGameEntry(out var favoriteEntry))
			UpdateSelectedGameDetailCard(favoriteEntry);
		if (detailCompatShortcutButton != null)
			detailCompatShortcutButton.Text = MultiLanguage.Get("FirstWindow.AdjustCompatShortcut", "Compatibility & Packs ->");
		if (detailLandscapeLockToggle != null)
			detailLandscapeLockToggle.Text = MultiLanguage.Get("OptionWindow.LockLandscape", "Lock Landscape");

		if (TryGetSelectedGameEntry(out var entry))
		{
			UpdateSelectedGameDetailCard(entry);
			UpdateSelectedGameCompatibilityHint(entry);
		}
		else
		{
			UpdateSelectedGameDetailCard(null);
		}
	}

	static bool HasSubDirectoryCaseInsensitive(string path, string name)
	{
		if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(name))
			return false;
		string trimmed = path.TrimEnd('/', '\\');
		if (uEmuera.Utils.DirectoryExists(trimmed + "/" + name)
			|| uEmuera.Utils.DirectoryExists(trimmed + "/" + name.ToUpperInvariant()))
			return true;

		// Android filesystem is case-sensitive: catch mixed-case folders like "Erb" or "Csv".
		try
		{
			using var dir = DirAccess.Open(trimmed);
			if (dir == null)
				return false;
			foreach (string sub in dir.GetDirectories())
			{
				if (string.Equals(sub, name, StringComparison.OrdinalIgnoreCase))
					return true;
			}
		}
		catch
		{
			// Ignore IO permission errors; treated as absent.
		}
		return false;
	}
}
