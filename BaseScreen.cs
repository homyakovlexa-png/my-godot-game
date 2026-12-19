using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class BaseScreen : Control
{
	private Label _res, _message, _cauldronLabel;
	private VBoxContainer _armyList, _crypt;
	private HBoxContainer _ingredients;
	private TextEdit _journal;
	private int _selected = -1;
	private readonly List<string> _cauldron = new();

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

		var root = new VBoxContainer();
		margin.AddChild(root);

		var top = new PanelContainer();
		_res = new Label();
		top.AddChild(_res);
		root.AddChild(top);

		var row = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		root.AddChild(row);

		var left = new PanelContainer { CustomMinimumSize = new Vector2(380, 0) };
		var leftBox = new VBoxContainer();
		left.AddChild(leftBox);
		leftBox.AddChild(new Label { Text = "Армия (выбери отряд)" });
		_armyList = new VBoxContainer();
		leftBox.AddChild(_armyList);
		row.AddChild(left);

		var tabs = new TabContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddChild(tabs);

		// Лазарет
		var lazaret = new VBoxContainer { Name = "Лазарет" };
		lazaret.AddChild(new Label
		{
			Text = "Лазарет полностью восстанавливает силы выбранного отряда и добавляет +15 верности.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		});
		var heal = new Button { Text = "Лечить выбранный отряд (1 действие)", CustomMinimumSize = new Vector2(0, 48) };
		heal.Pressed += Heal;
		lazaret.AddChild(heal);
		tabs.AddChild(lazaret);

		// Склеп
		var crypt = new VBoxContainer { Name = "Склеп" };
		crypt.AddChild(new Label
		{
			Text = "Из тел павших врагов можно поднять новых бойцов. За одно действие поднимается до 10.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		});
		_crypt = new VBoxContainer();
		crypt.AddChild(_crypt);
		tabs.AddChild(crypt);

		// Лаборатория
		var lab = new VBoxContainer { Name = "Лаборатория" };
		lab.AddChild(new Label
		{
			Text = "Положи в котёл от 2 до 4 ингредиентов. Их свойства скрыты: смотри на дым и записывай результат в журнал.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		});
		_ingredients = new HBoxContainer();
		lab.AddChild(_ingredients);
		_cauldronLabel = new Label();
		lab.AddChild(_cauldronLabel);
		var brewRow = new HBoxContainer();
		var brew = new Button { Text = "Сварить (1 действие)", CustomMinimumSize = new Vector2(0, 48), SizeFlagsHorizontal = SizeFlags.ExpandFill };
		brew.Pressed += Brew;
		var clear = new Button { Text = "Очистить котёл", CustomMinimumSize = new Vector2(0, 48) };
		clear.Pressed += () => { _cauldron.Clear(); Refresh(); };
		brewRow.AddChild(brew);
		brewRow.AddChild(clear);
		lab.AddChild(brewRow);
		tabs.AddChild(lab);

		// Журнал
		var journalPage = new VBoxContainer { Name = "Журнал" };
		journalPage.AddChild(new Label { Text = "Запоминает не игра, а ты. Записывай составы и наблюдения." });
		_journal = new TextEdit
		{
			Text = LoadJournal(),
			PlaceholderText = "Например: два вереска дали зелёный дым и Узду…",
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		_journal.TextChanged += SaveJournal;
		journalPage.AddChild(_journal);
		tabs.AddChild(journalPage);

		_message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
		root.AddChild(_message);

		var back = new Button { Text = "Вернуться на карту", CustomMinimumSize = new Vector2(0, 48) };
		back.Pressed += () => GetTree().ChangeSceneToFile("res://map_screen.tscn");
		root.AddChild(back);

		Refresh();
	}

	private static void ClearChildren(Node box)
	{
		foreach (Node c in box.GetChildren()) { box.RemoveChild(c); c.QueueFree(); }
	}

	private void Refresh()
	{
		var p = GameState.Potions;
		_res.Text = $"Действия: {GameState.Actions}/{GameState.MaxActions}     Зелья: Узда {p[0]} · Ярость {p[1]} · Ускорение {p[2]} · Сыворотка {p[3]}";

		ClearChildren(_armyList);
		for (int i = 0; i < GameState.Army.Count; i++)
		{
			int index = i;
			var a = GameState.Army[i];
			var b = new Button
			{
				Text = $"{a.Name} ×{(a.Hp + 9) / 10} · силы {a.Hp * 100 / System.Math.Max(1, a.MaxHp)}% · верность {a.Loyalty}",
				ToggleMode = true,
				ButtonPressed = index == _selected,
				Alignment = HorizontalAlignment.Left,
			};
			b.Pressed += () => { _selected = index; Refresh(); };
			_armyList.AddChild(b);
		}

		ClearChildren(_crypt);
		bool any = false;
		foreach (var kv in GameState.Bodies.Where(k => k.Value > 0).ToList())
		{
			any = true;
			string name = kv.Key;
			var line = new HBoxContainer();
			line.AddChild(new Label { Text = $"{name}: тел {kv.Value}", SizeFlagsHorizontal = SizeFlags.ExpandFill });
			var btn = new Button { Text = "Поднять до 10 (1 действие)" };
			btn.Pressed += () => RaiseBodies(name);
			line.AddChild(btn);
			_crypt.AddChild(line);
		}
		if (!any) _crypt.AddChild(new Label { Text = "Пока нет тел. Они остаются после побед над врагом." });

		ClearChildren(_ingredients);
		foreach (var kv in GameState.Ingredients)
		{
			string name = kv.Key;
			int free = kv.Value - _cauldron.Count(x => x == name);
			var btn = new Button { Text = $"{name} ×{free}", Disabled = free <= 0 || _cauldron.Count >= 4 };
			btn.Pressed += () => { _cauldron.Add(name); Refresh(); };
			_ingredients.AddChild(btn);
		}
		_cauldronLabel.Text = _cauldron.Count == 0 ? "Котёл пуст" : "В котле: " + string.Join(", ", _cauldron);
	}

	private bool Spend()
	{
		if (GameState.Actions <= 0)
		{
			_message.Text = "Действия закончились. Они вернутся после следующего боя.";
			return false;
		}
		GameState.Actions--;
		return true;
	}

	private void Heal()
	{
		if (_selected < 0 || _selected >= GameState.Army.Count) { _message.Text = "Сначала выбери отряд слева."; return; }
		if (!Spend()) return;
		var a = GameState.Army[_selected];
		a.Hp = a.MaxHp;
		a.Loyalty = Mathf.Min(100, a.Loyalty + 15);
		_message.Text = $"Лазарет: {a.Name} восстановили силы, верность +15.";
		Refresh();
	}

	private void RaiseBodies(string name)
	{
		if (!Spend()) return;
		int k = Mathf.Min(10, GameState.Bodies[name]);
		GameState.Bodies[name] -= k;
		GameState.Raise(name, k);
		_message.Text = $"Склеп: поднято {k} бойцов ({name}).";
		Refresh();
	}

	private void Brew()
	{
		if (_cauldron.Count < 2) { _message.Text = "Положи в котёл хотя бы два ингредиента."; return; }
		if (!Spend()) return;
		var (potion, hint) = Mix(_cauldron);
		foreach (var it in _cauldron) GameState.Ingredients[it]--;
		_cauldron.Clear();
		if (potion >= 0)
		{
			GameState.Potions[potion]++;
			_message.Text = $"Над котлом поднялся {hint}. Получено зелье: {GameState.PotionNames[potion]}.";
		}
		else
		{
			_message.Text = $"Над котлом поднялся {hint}. Смесь негодная, ингредиенты потеряны.";
		}
		Refresh();
	}

	// Возвращает номер зелья (-1 — неудача) и подсказку по цвету дыма.
	private static (int, string) Mix(List<string> items)
	{
		var q = new int[4];
		foreach (var it in items)
			for (int i = 0; i < 4; i++) q[i] += GameState.Qualities[it][i];

		int m = System.Math.Min(q[0], q[1]);   // Покорность и Ярость гасят друг друга
		q[0] -= m;
		q[1] -= m;

		int best = 0;
		for (int i = 1; i < 4; i++) if (q[i] > q[best]) best = i;
		bool tie = false;
		for (int i = 0; i < 4; i++) if (i != best && q[i] == q[best]) tie = true;

		string[] hints = { "зелёный дым", "красный дым", "жёлтый дым", "фиолетовый дым" };
		string hint = q[best] == 0 ? "серый дымок" : hints[best];

		if (q[best] < 3 || tie || best == 3) return (-1, hint);
		if (best == 0) return (q[0] >= 6 ? 3 : 0, hint);   // Узда или Сыворотка
		if (best == 1) return (1, hint);                    // Яд ярости
		return (2, hint);                                   // Ускорение
	}

	private void SaveJournal()
	{
		GameState.Journal = _journal.Text;
		using var f = FileAccess.Open("user://journal.txt", FileAccess.ModeFlags.Write);
		f?.StoreString(_journal.Text);
	}

	private static string LoadJournal()
	{
		if (!string.IsNullOrEmpty(GameState.Journal)) return GameState.Journal;
		if (!FileAccess.FileExists("user://journal.txt")) return "";
		using var f = FileAccess.Open("user://journal.txt", FileAccess.ModeFlags.Read);
		GameState.Journal = f?.GetAsText() ?? "";
		return GameState.Journal;
	}
}
