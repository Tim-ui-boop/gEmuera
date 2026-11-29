using System;
using System.Collections.Generic;
using Godot;

internal static class MultiLanguage
{
	// Fired on the calling thread right after a new language is loaded. Language
	// switching only happens from the UI thread (OptionWindow.OnLanguageSelected),
	// so subscribers refresh their node texts directly; refresh handlers must be
	// idempotent because Load() may also run for the same language.
	public static event Action LanguageChanged;

	const string SettingsPath = "user://settings.cfg";
	const string Section = "Display";
	const string LanguageKey = "Language";

	static Dictionary<string, string> texts = new Dictionary<string, string>();
	static Dictionary<string, string> fallbackTexts = new Dictionary<string, string>();
	static bool loaded = false;
	static string currentLanguage = null;

	/// <summary>
	/// 当前生效的语言 id。未加载时按"已保存偏好 → 系统区域 → default"推导，
	/// 与 <see cref="Load"/> 的解析顺序保持一致，避免设置窗下拉框与界面文字不一致。
	/// </summary>
	public static string CurrentLanguage
	{
		get
		{
			if (currentLanguage != null)
				return currentLanguage;
			string saved = LoadSavedLanguage();
			return string.IsNullOrEmpty(saved) ? DetectSystemLanguage() : saved;
		}
	}

	public static void Load(string lang = null)
	{
		bool explicitLanguage = !string.IsNullOrEmpty(lang);
		if (!explicitLanguage)
			lang = LoadSavedLanguage();
		if (string.IsNullOrEmpty(lang))
			// Default to English when no language preference is saved yet.
			// Users can switch to zh_cn / jp anytime from the launcher or settings.
			lang = "en_us";

		string previous = currentLanguage;
		loaded = true;
		currentLanguage = lang;
		texts.Clear();
		fallbackTexts.Clear();

		// Always load English as a secondary fallback so missing keys in other
		// language files degrade cleanly to English instead of raw C# fallbacks.
		if (!string.Equals(lang, "en_us", StringComparison.OrdinalIgnoreCase))
			LoadFileInto("res://assets/lang/en_us.txt", fallbackTexts);

		var path = $"res://assets/lang/{lang}.txt";
		if (!Godot.FileAccess.FileExists(path))
			path = "res://assets/lang/en_us.txt";
		if (!Godot.FileAccess.FileExists(path))
			path = "res://assets/lang/default.txt";
		if (Godot.FileAccess.FileExists(path))
			LoadFileInto(path, texts);

		if (explicitLanguage)
			SaveLanguage(lang);

		// Notify UI that cached one-time texts must be re-read. Fire only on an
		// actual language change so repeated Load() calls stay cheap and refresh
		// handlers stay idempotent.
		if (previous != currentLanguage)
			LanguageChanged?.Invoke();
	}

	static void LoadFileInto(string path, Dictionary<string, string> target)
	{
		if (!Godot.FileAccess.FileExists(path))
			return;
		var content = Godot.FileAccess.GetFileAsString(path);
		var lines = content.Split('\n');
		foreach (var line in lines)
		{
			var trimmed = line.Trim();
			if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith(";"))
				continue;
			var idx = trimmed.IndexOf('=');
			if (idx < 0)
				continue;
			var key = trimmed.Substring(0, idx).Trim();
			var value = trimmed.Substring(idx + 1).Trim();
			target[key] = value;
		}
	}

	public static string Get(string key, string fallback = null)
	{
		if (!loaded)
			Load();
		if (texts.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
			return value;
		if (fallbackTexts.TryGetValue(key, out var enValue) && !string.IsNullOrEmpty(enValue))
			return enValue;
		return fallback ?? key;
	}

	static string LoadSavedLanguage()
	{
		var cfg = new ConfigFile();
		if (cfg.Load(SettingsPath) != Error.Ok)
			return null;
		var value = (string)cfg.GetValue(Section, LanguageKey, "");
		return string.IsNullOrEmpty(value) ? null : value;
	}

	static string DetectSystemLanguage()
	{
		return "en_us";
	}

	static void SaveLanguage(string lang)
	{
		var cfg = new ConfigFile();
		cfg.Load(SettingsPath);
		cfg.SetValue(Section, LanguageKey, lang);
		cfg.Save(SettingsPath);
	}
}
