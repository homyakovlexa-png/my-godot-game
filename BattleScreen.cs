using System.Collections.Generic;
using Godot;

public partial class BattleScreen : Control
{
	private static readonly string[] PotionNames = { "Узда", "Ярость", "Ускорение", "Сыворотка" };
	private static readonly string[] PotionHints =
	{
		"Верность +20, пять раундов потери вдвое меньше",
		"Инициатива ×2,5, урон ×1,5. После боя −20 верности",
		"Ходьба ×1,5 на один ход",
		"Верность +40, стек заторможен",
	};
	private static readonly string[] PotionColors = { "7dd34f", "e0503b", "e0c341", "9a6bd6" };
	private readonly List<Button> _potionButtons = new();

	public override void _Ready()
	{
		Theme = BuildTheme();
		var field = GetNode<HexField>("%HexField");
		field.StackSelected += SetStack;
		field.QueueChanged += RefreshQueue;
		field.PotionsChanged += RefreshPotions;
		field.BattleEnded += ShowResult;
		field.LogMessage += text => GetNode<RichTextLabel>("%LogLabel").AppendText(text + "\n");
		GetNode<Button>("%WaitButton").Pressed += field.Wait;
		GetNode<Button>("%DefendButton").Pressed += field.Defend;
		BuildPotions();
	}

	private static StyleBoxFlat Box(Color bg, Color border, int radius = 6, int pad = 14)
	{
		var s = new StyleBoxFlat
		{
			BgColor = bg,
			BorderColor = border,
			CornerRadiusTopLeft = radius,
			CornerRadiusTopRight = radius,
			CornerRadiusBottomLeft = radius,
			CornerRadiusBottomRight = radius,
			ContentMarginLeft = pad,
			ContentMarginRight = pad,
			ContentMarginTop = pad,
			ContentMarginBottom = pad,
		};
		s.SetBorderWidthAll(1);
		return s;
	}

	private static Theme BuildTheme()
	{
		var text = new Color("e8dcc0");
		var border = new Color("4a3b2a");
		var gold = new Color("c9a35a");
		var theme = new Theme();

		theme.SetStylebox("panel", "PanelContainer", Box(new Color("211a14"), border));

		theme.SetStylebox("normal", "Button", Box(new Color("2a2118"), border, 4, 10));
		theme.SetStylebox("hover", "Button", Box(new Color("3a2e22"), gold, 4, 10));
		theme.SetStylebox("pressed", "Button", Box(new Color("14100d"), gold, 4, 10));
		theme.SetColor("font_color", "Button", text);
		theme.SetColor("font_hover_color", "Button", new Color("ffffff"));
		theme.SetFontSize("font_size", "Button", 15);

		theme.SetColor("font_color", "Label", text);
		theme.SetFontSize("font_size", "Label", 14);

		theme.SetConstant("separation", "VBoxContainer", 12);
		theme.SetConstant("separation", "HBoxContainer", 12);
		theme.SetColor("default_color", "RichTextLabel", new Color("a8987c"));
		theme.SetFontSize("normal_font_size", "RichTextLabel", 13);
		return theme;
	}
	
	private void ShowResult(bool win, int rounds, int left, int lost)
	{
		var overlay = new ColorRect { Color = new Color(0, 0, 0, 0.6f), MouseFilter = MouseFilterEnum.Stop };
		overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		var center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		overlay.AddChild(center);

		var panel = new PanelContainer { CustomMinimumSize = new Vector2(420, 0) };
		center.AddChild(panel);

		var box = new VBoxContainer();
		panel.AddChild(box);

		var title = new Label
		{
			Text = win ? "Победа" : "Поражение",
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		title.AddThemeFontSizeOverride("font_size", 32);
		title.AddThemeColorOverride("font_color", win ? new Color("6fae8b") : new Color("b5493b"));
		box.AddChild(title);

		box.AddChild(new Label
		{
			Text = $"Раундов: {rounds}\nВыжило бойцов: {left}\nПотери: {lost}",
			HorizontalAlignment = HorizontalAlignment.Center,
		});

		var again = new Button { Text = "Начать заново" };
		again.Pressed += () => GetTree().ReloadCurrentScene();
		box.AddChild(again);
		if (win) GameState.Done.Add(GameState.Selected);
		var back = new Button { Text = "Вернуться на карту" };
		back.Pressed += () => GetTree().ChangeSceneToFile("res://map_screen.tscn");
		box.AddChild(back);

		AddChild(overlay);
	}
	private void SetStack(string name, int count, int initiative, int speed, int loyalty)
	{
		GetNode<Label>("%NameLabel").Text = $"{name} ×{count}";
		GetNode<Label>("%StatsLabel").Text = $"Инициатива {initiative} · Скорость {speed}";

		string stage = loyalty >= 70 ? "Верные" : loyalty >= 40 ? "Беспокойные" : loyalty >= 15 ? "Одичавшие" : "Прорыв";
		GetNode<Label>("%LoyaltyLabel").Text = $"Верность: {loyalty}% · {stage}";

		var bar = GetNode<ProgressBar>("%LoyaltyBar");
		bar.Value = loyalty;
		bar.ShowPercentage = false;

		Color color = loyalty >= 70 ? new Color("6fae8b")
					: loyalty >= 40 ? new Color("e0c341")
					: loyalty >= 15 ? new Color("b5493b")
					: new Color("3a3329");
		bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = color });
	}

	private void RefreshQueue()
	{
		var row = GetNode<HBoxContainer>("%QueueRow");
		foreach (Node child in row.GetChildren()) child.QueueFree();
		foreach (var item in GetNode<HexField>("%HexField").GetQueue())
		{
			var color = item.Active ? new Color("c9a35a") : item.Player ? new Color("6fae8b") : new Color("b5493b");
			var box = Box(new Color("211a14"), color, 4, 4);
			box.SetBorderWidthAll(item.Active ? 3 : 2);
			var label = new Label
			{
				Text = item.Abbr,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				CustomMinimumSize = new Vector2(item.Active ? 52 : 44, item.Active ? 52 : 44),
			};
			label.AddThemeStyleboxOverride("normal", box);
			row.AddChild(label);
		}
	}

	private void BuildPotions()
	{
		var row = GetNode<HBoxContainer>("%PotionRow");
		for (int i = 0; i < PotionNames.Length; i++)
		{
			int index = i;
			var btn = new Button
			{
				TooltipText = PotionHints[i],
				CustomMinimumSize = new Vector2(0, 64),
				SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			};
			btn.AddThemeColorOverride("font_color", new Color(PotionColors[i]));
			btn.Pressed += () => OnPotionPressed(index);
			row.AddChild(btn);
			_potionButtons.Add(btn);
		}
		RefreshPotions();
	}

	private void RefreshPotions()
	{
		var field = GetNode<HexField>("%HexField");
		for (int i = 0; i < _potionButtons.Count; i++)
		{
			int count = field.GetPotionCount(i);
			_potionButtons[i].Text = $"{i + 1}  {PotionNames[i]} ×{count}";
			_potionButtons[i].Disabled = count == 0;
		}
	}

	private void OnPotionPressed(int index)
	{
		GetNode<HexField>("%HexField").BeginPotion(index);
	}

	public override void _UnhandledKeyInput(InputEvent @event)
	{
		if (@event is InputEventKey key && key.Pressed && !key.Echo)
		{
			var field = GetNode<HexField>("%HexField");
			if (key.Keycode == Key.Escape) { field.CancelPotion(); return; }
			if (key.Keycode == Key.W) { field.Wait(); return; }
			if (key.Keycode == Key.D) { field.Defend(); return; }
			int index = (int)key.Keycode - (int)Key.Key1;
			if (index >= 0 && index < PotionNames.Length) OnPotionPressed(index);
		}
	}
}
