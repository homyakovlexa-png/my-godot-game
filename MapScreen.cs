using Godot;

public partial class MapScreen : Control
{
	private IslandMap _map;
	private Label _region, _title, _info;
	private Button _start;

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		Theme = UiTheme.Build();

		var bg = new ColorRect { Color = new Color("14100d") };
		bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(bg);

		var margin = new MarginContainer();
		margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		foreach (var side in new[] { "left", "top", "right", "bottom" })
			margin.AddThemeConstantOverride("margin_" + side, 16);
		AddChild(margin);

		var row = new HBoxContainer();
		margin.AddChild(row);

		_map = new IslandMap
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		_map.CountySelected += Show;
		row.AddChild(_map);

		var panel = new PanelContainer { CustomMinimumSize = new Vector2(332, 0) };
		row.AddChild(panel);
		var box = new VBoxContainer();
		panel.AddChild(box);

		_region = new Label();
		_region.AddThemeColorOverride("font_color", new Color("a8987c"));
		box.AddChild(_region);

		_title = new Label();
		_title.AddThemeFontSizeOverride("font_size", 24);
		_title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		box.AddChild(_title);

		_info = new Label
		{
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		box.AddChild(_info);

		_start = new Button { CustomMinimumSize = new Vector2(0, 48) };
		_start.Pressed += () => GetTree().ChangeSceneToFile("res://battle_screen.tscn");
		box.AddChild(_start);

		if (!GameState.IsAvailable(GameState.Selected))
			for (int i = 0; i < GameState.Counties.Count; i++)
				if (GameState.IsAvailable(i) && !GameState.IsDone(i)) { GameState.Selected = i; break; }
		Show(GameState.Selected);
	}

	private void Show(int i)
	{
		var c = GameState.Counties[i];
		_region.Text = c.Playable ? $"{c.Region} · графство {i + 1}" : "Регион ещё закрыт";
		_title.Text = c.Playable ? c.Name : "Закрыто";
		_info.Text = c.Playable
			? $"Цель: {c.Goal}\n\nВраг: {c.Enemy}\n\nНаграда: {c.Reward}"
			: "Этот регион откроется после победы над ландлордом Эшмура.";
		_info.Text += "\n\nАрмия:\n" + string.Join("\n",
			GameState.Army.ConvertAll(a => $"{a.Name} ×{(a.Hp + 9) / 10} · верность {a.Loyalty}"));
		bool done = GameState.IsDone(i);
		bool available = GameState.IsAvailable(i);
		_start.Disabled = !available;
		_start.Text = done ? "Пройти снова" : available ? "Начать уровень" : "Недоступно";
		_map.QueueRedraw();
	}
}
