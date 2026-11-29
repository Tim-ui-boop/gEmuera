using Godot;
using MinorShift.Emuera;
using MinorShift.Emuera.GameView;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public partial class EmueraContent : Control
{
	// Plain-text fallback pattern for older Era menus that print choices like
	// "[100] Proceed", "100 Proceed", "100 - Proceed", or "100. Proceed"
	// without creating clickable ConsoleButtonString tokens.
	static readonly Regex PlainChoiceLineRegex = new Regex(
		@"^\s*(?:\[\s*(-?\d{1,6})\s*\]|(-?\d{1,6})\s*(?:[\.\)\-:]|\s+))\s*(.+?)\s*$",
		RegexOptions.Compiled);

	static readonly Regex BareNumericTriggerRegex = new Regex(
		@"^\[?\s*-?\d{1,6}\s*\]?$",
		RegexOptions.Compiled);

	const int PlainTextFallbackMaxLines = 36;
	const int MaxEnrichedQuickLabelChars = 48;

	// Resolve which button generation should populate the Quick Choices panel.
	// Falls back cleanly when the core console has advanced or when choices remain
	// visible on screen after a non-button prompt line.
	long ResolveQuickPanelTargetGeneration()
	{
		if (lastButtonGeneration >= 0 && buttonGenerationLineNumbers.ContainsKey(lastButtonGeneration))
			return lastButtonGeneration;

		var console = GlobalStatic.Console;
		if (console != null)
		{
			int coreGen = console.LastButtonGeneration;
			if (coreGen >= 0 && buttonGenerationLineNumbers.ContainsKey(coreGen))
				return coreGen;
		}

		if (maxRenderedButtonGeneration >= 0 && buttonGenerationLineNumbers.ContainsKey(maxRenderedButtonGeneration))
			return maxRenderedButtonGeneration;

		if (buttonGenerationLineNumbers.ContainsKey(0))
			return 0;

		return lastButtonGeneration;
	}

	// Collect all selectable buttons for the active generation (plus always-valid
	// Generation == 0 buttons, matching EmueraConsole.cs). If no real buttons exist
	// while waiting for input, falls back to scanning recent lines for plain-text
	// numbered choices like "100 proceed".
	List<(int lineNo, List<(string text, Godot.Color color, string code)> buttons)> CollectQuickButtonGroupsForQuickPanel(out long effectiveGeneration)
	{
		effectiveGeneration = ResolveQuickPanelTargetGeneration();
		var lineGroups = new List<(int lineNo, List<(string text, Godot.Color color, string code)> buttons)>();

		var targetRows = new SortedSet<int>();
		if (effectiveGeneration >= 0
			&& buttonGenerationLineNumbers.TryGetValue(effectiveGeneration, out var genRows)
			&& genRows != null)
		{
			foreach (int row in genRows)
				targetRows.Add(row);
		}
		if (effectiveGeneration != 0
			&& buttonGenerationLineNumbers.TryGetValue(0, out var universalRows)
			&& universalRows != null)
		{
			foreach (int row in universalRows)
				targetRows.Add(row);
		}

		foreach (int lineNo in targetRows)
		{
			if (!lineObjects.TryGetValue(lineNo, out var line))
				continue;
			var lineButtons = new List<(string text, Godot.Color color, string code)>();
			CollectQuickButtonsForGeneration(line, lineButtons, effectiveGeneration);
			if (lineButtons.Count > 0)
				lineGroups.Add((lineNo, lineButtons));
		}

		if (lineGroups.Count == 0)
			CollectPlainTextFallbackQuickButtons(lineGroups);

		return lineGroups;
	}

	void CollectQuickButtonsForGeneration(
		ConsoleDisplayLine line,
		List<(string text, Godot.Color color, string code)> output,
		long targetGeneration)
	{
		if (line?.Buttons == null || output == null)
			return;

		var buttons = line.Buttons;
		for (int i = 0; i < buttons.Length; i++)
		{
			var btn = buttons[i];
			if (btn == null)
				continue;

			if (btn.IsButton && (btn.Generation == targetGeneration || btn.Generation == 0))
			{
				string text = (btn.ToString() ?? "").Trim();
				if (string.IsNullOrEmpty(text))
					text = (btn.Title ?? "").Trim();

				// When an Era game prints "[100] Proceed" via PRINTL, Emuera often splits
				// "[100]" (button) and " Proceed" (adjacent non-button text). Merge that
				// trailing label into the QuickButton display text while keeping btn.Inputs.
				if (BareNumericTriggerRegex.IsMatch(text) && i + 1 < buttons.Length)
				{
					var next = buttons[i + 1];
					if (next != null && !next.IsButton)
					{
						string suffix = (next.ToString() ?? "").Trim();
						if (!string.IsNullOrEmpty(suffix) && !IsDividerOnlyText(suffix))
						{
							text = TrimQuickLabel(text + " " + suffix);
						}
					}
				}

				if (string.IsNullOrEmpty(text))
					text = btn.Inputs ?? "";
				if (!string.IsNullOrEmpty(btn.Inputs))
					output.Add((text, GetQuickButtonColor(btn), btn.Inputs));
			}

			if (btn.StrArray == null)
				continue;
			foreach (var part in btn.StrArray)
			{
				if (part is ConsoleDivPart div && div.Children != null)
				{
					foreach (var childLine in div.Children)
						CollectQuickButtonsForGeneration(childLine, output, targetGeneration);
				}
			}
		}
	}

	void CollectPlainTextFallbackQuickButtons(
		List<(int lineNo, List<(string text, Godot.Color color, string code)> buttons)> lineGroups)
	{
		var console = GlobalStatic.Console;
		if (console == null || !console.IsWaitInputState)
			return;
		if (lineNumbers == null || lineNumbers.Count == 0)
			return;

		var recentLineNos = new List<int>(PlainTextFallbackMaxLines);
		foreach (int lineNo in lineNumbers.Reverse())
		{
			recentLineNos.Add(lineNo);
			if (recentLineNos.Count >= PlainTextFallbackMaxLines)
				break;
		}
		recentLineNos.Reverse();

		var seenCodes = new HashSet<string>(StringComparer.Ordinal);
		var defaultColor = Config.ForeColor.ToGodotColor();

		for (int i = 0; i < recentLineNos.Count; i++)
		{
			int lineNo = recentLineNos[i];
			if (!lineObjects.TryGetValue(lineNo, out var line) || line?.Buttons == null)
				continue;

			string rawLine = BuildPlainLineText(line);
			if (string.IsNullOrWhiteSpace(rawLine))
				continue;

			var match = PlainChoiceLineRegex.Match(rawLine);
			if (!match.Success)
				continue;

			string code = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
			string labelText = match.Groups[3].Value.Trim();
			if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(labelText) || IsDividerOnlyText(labelText))
				continue;
			if (!seenCodes.Add(code))
				continue;

			string display = TrimQuickLabel("[" + code + "] " + labelText);
			var rowList = new List<(string text, Godot.Color color, string code)>
			{
				(display, defaultColor, code)
			};
			lineGroups.Add((lineNo, rowList));
		}
	}

	static string BuildPlainLineText(ConsoleDisplayLine line)
	{
		if (line?.Buttons == null || line.Buttons.Length == 0)
			return "";
		var sb = new System.Text.StringBuilder();
		for (int i = 0; i < line.Buttons.Length; i++)
		{
			var btn = line.Buttons[i];
			if (btn == null)
				continue;
			string part = btn.ToString();
			if (!string.IsNullOrEmpty(part))
				sb.Append(part);
		}
		return sb.ToString();
	}

	static bool IsDividerOnlyText(string text)
	{
		for (int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if (char.IsLetterOrDigit(c))
				return false;
		}
		return true;
	}

	static string TrimQuickLabel(string text)
	{
		if (string.IsNullOrEmpty(text) || text.Length <= MaxEnrichedQuickLabelChars)
			return text;
		return text.Substring(0, MaxEnrichedQuickLabelChars - 1).TrimEnd() + "...";
	}
}
