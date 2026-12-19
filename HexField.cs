using System.Collections.Generic;
using System.Linq;
using Godot;

public class QueueItem
{
	public string Abbr = "";
	public bool Player;
	public bool Active;
}

public partial class HexField : Control
{
	[Signal] public delegate void StackSelectedEventHandler(string name, int count, int initiative, int speed, int loyalty);
	[Signal] public delegate void QueueChangedEventHandler();
	[Signal] public delegate void PotionsChangedEventHandler();
	[Signal] public delegate void BattleEndedEventHandler(bool win, int rounds, int left, int lost);
	[Signal] public delegate void LogMessageEventHandler(string text);

	private const int Cols = 12;
	private const int Rows = 10;

	private static readonly string[] PotionNames = { "Узда", "Ярость", "Ускорение", "Сыворотка" };

	private class Squad
	{
		public string Name = "";
		public int Hp, MaxHp, Col, Row, BaseInitiative, BaseSpeed, Loyalty, Damage, BridleRounds;
		public bool Player, Defending, Rage, Sluggish, Haste;
		public float Gauge;

		public int Count => (Hp + 9) / 10;
		public string Abbr => Name.Length >= 2 ? Name.Substring(0, 2).ToUpper() : Name.ToUpper();
		// 0 Верные, 1 Беспокойные, 2 Одичавшие, 3 Прорыв
		public int Stage => !Player ? 0 : Loyalty >= 70 ? 0 : Loyalty >= 40 ? 1 : Loyalty >= 15 ? 2 : 3;
		public float Initiative => BaseInitiative * (Rage ? 2.5f : 1f) * (Sluggish ? 0.8f : 1f) * (Stage == 2 ? 1.25f : 1f);
		public int Speed => Mathf.RoundToInt(BaseSpeed * (Haste ? 1.5f : 1f));
		public float DamageMul => (Rage ? 1.5f : 1f) * (Sluggish ? 0.9f : 1f);
	}

	private static Squad S(string name, int count, int col, int row, int init, int speed, int dmg, int loyalty, bool player)
		=> new Squad { Name = name, Hp = count * 10, MaxHp = count * 10, Col = col, Row = row, BaseInitiative = init, BaseSpeed = speed, Damage = dmg, Loyalty = loyalty, Player = player };

	private readonly List<Squad> _squads = new();
	
	private readonly int[] _potions = new int[4];
	private readonly System.Random _rng = new();

	private Squad _active;
	private bool _awaitingPlayer;
	private bool _potionUsed;
	private int _pendingPotion = -1;
	private int _round = 1;
	private int _startUnits;
	private int _turnsThisRound;
	private Vector2I _hover = new Vector2I(-1, -1);

	private void Log(string text)
	{
		GD.Print(text);
		EmitSignal(SignalName.LogMessage,text);
	}
	private void LoadLevel()
	{
		System.Array.Copy(GameState.Potions, _potions, 4);
		int i = 0;
		foreach (var a in GameState.Army)
		{
			var (init, speed, dmg) = GameState.Units[a.Name];
			var sq = S(a.Name, 1, 1 + i / 5, 1 + 2 * (i % 5), init, speed, dmg, a.Loyalty, true);
			sq.Hp = a.Hp;
			sq.MaxHp = a.MaxHp;
			_squads.Add(sq);
			i++;
		}
		foreach (var d in GameState.Counties[GameState.Selected].EnemyArmy)
		{
			var (init, speed, dmg) = GameState.Units[d.Name];
			_squads.Add(S(d.Name, d.Count, d.Col, d.Row, init, speed, dmg, 100, false));
		}
	}
	public override void _Ready()
	{
		Resized += QueueRedraw;
		MouseExited += () => { _hover = new Vector2I(-1, -1); QueueRedraw(); };
		LoadLevel();
		_startUnits = _squads.Where(s => s.Player).Sum(s => s.Count);
		CallDeferred(nameof(NextTurn));
	}

	// ---------- Очередь ходов ----------

	private void NextTurn()
	{
		_squads.RemoveAll(s => s.Hp <= 0);
		if (!_squads.Any(s => s.Player) || !_squads.Any(s => !s.Player)) { EndBattle(); return; }

		while (true)
		{
			var ready = _squads.Where(s => s.Gauge >= 100).OrderByDescending(s => s.Gauge).FirstOrDefault();
			if (ready != null) { _active = ready; break; }
			foreach (var s in _squads) s.Gauge += s.Initiative;
		}

		_active.Defending = false;
		CountTurn();

		_potionUsed = false;
		_pendingPotion = -1;
		bool auto = !_active.Player;
		if (_active.Player && _active.Stage == 2)
		{
			Log($"{_active.Name} одичали и действуют сами");
			auto = true;
		}
		else if (_active.Player && _active.Stage == 1 && _rng.NextDouble() < 0.25)
		{
			Log($"{_active.Name} игнорируют приказ");
			auto = true;
		}

		_awaitingPlayer = !auto;
		if (_active.Player) EmitCard(_active);
		EmitSignal(SignalName.QueueChanged);
		QueueRedraw();

		if (auto)
		{
			var me = _active;
			GetTree().CreateTimer(0.7).Timeout += () => { if (_active == me) AutoTurn(); };
		}
	}

	private void CountTurn()
	{
		_turnsThisRound++;
		if (_turnsThisRound < _squads.Count) return;
		_turnsThisRound = 0;
		_round++;
		Log($"--- Раунд {_round} ---");
		foreach (var s in _squads.Where(x => x.Player).ToList())
		{
			float mult = s.Stage == 1 ? 1.5f : s.Stage == 2 ? 2f : 1f;
			if (s.BridleRounds > 0) { mult *= 0.5f; s.BridleRounds--; }
			ChangeLoyalty(s, -Mathf.RoundToInt(2 * mult), "бой");
		}
	}

	private void EndTurn(float cost = 100f)
	{
		_awaitingPlayer = false;
		if (_active != null)
		{
			_active.Gauge -= cost;
			_active.Haste = false;
		}
		NextTurn();
	}

	private void EndBattle()
	{
		bool win = _squads.Any(s => s.Player);
		Log(win ? "Победа!" : "Поражение");
		if (win)
		{
			foreach (var s in _squads.Where(x => x.Player && x.Rage).ToList())
				ChangeLoyalty(s, -20, "Ярость, успокоение");

			GameState.Army.Clear();
			foreach (var s in _squads.Where(x => x.Player))
			{
				int heal = Mathf.RoundToInt((s.MaxHp - s.Hp) * 0.25f);
				GameState.Army.Add(new ArmyStack { Name = s.Name, Hp = s.Hp + heal, MaxHp = s.MaxHp, Loyalty = Mathf.Max(0, s.Loyalty - 3) });
			}
			System.Array.Copy(_potions, GameState.Potions, 4);

			if (!GameState.IsDone(GameState.Selected))
			{
				foreach (var d in GameState.Counties[GameState.Selected].EnemyArmy)
				{
					GameState.Bodies[d.Name] = (GameState.Bodies.TryGetValue(d.Name, out var n) ? n : 0) + d.Count;
					Log($"Тела павших: {d.Name} +{d.Count}");
				}
				GameState.Ingredients["Вереск"] += 2;
				GameState.Ingredients["Могильный мох"] += 2;
				GameState.Ingredients["Красный лишайник"] += 2;
				if (GameState.Counties[GameState.Selected].Castle) GameState.Ingredients["Костная мука"] += 2;
			}
			GameState.Actions = GameState.MaxActions;
		}

		int left = _squads.Where(s => s.Player).Sum(s => s.Count);
		_active = null;
		_awaitingPlayer = false;
		EmitSignal(SignalName.QueueChanged);
		EmitSignal(SignalName.BattleEnded, win, _round, left, Mathf.Max(0, _startUnits - left));
		QueueRedraw();
	}

	public List<QueueItem> GetQueue()
	{
		var list = new List<QueueItem>();
		if (_active == null) return list;
		var squads = _squads.ToList();
		var g = squads.Select(s => s.Gauge).ToArray();
		for (int n = 0; n < 10; n++)
		{
			int idx = -1;
			while (idx == -1)
			{
				for (int i = 0; i < g.Length; i++)
					if (g[i] >= 100 && (idx == -1 || g[i] > g[idx])) idx = i;
				if (idx == -1)
					for (int i = 0; i < g.Length; i++) g[i] += squads[i].Initiative;
			}
			list.Add(new QueueItem { Abbr = squads[idx].Abbr, Player = squads[idx].Player, Active = n == 0 });
			g[idx] -= 100;
		}
		return list;
	}

	public void Wait()
	{
		if (!_awaitingPlayer) return;
		EndTurn(50f);
	}

	public void Defend()
	{
		if (!_awaitingPlayer) return;
		_active.Defending = true;
		EndTurn();
	}

	// ---------- Верность ----------

	private void ChangeLoyalty(Squad s, int delta, string reason)
	{
		if (!s.Player) return;
		int old = s.Loyalty;
		s.Loyalty = Mathf.Clamp(s.Loyalty + delta, 0, 100);
		if (s.Loyalty == old) return;
		Log($"{s.Name}: верность {old} → {s.Loyalty} ({reason})");
		if (s.Stage == 3)
		{
			s.Player = false;
			Log($"{s.Name} вышли из подчинения и стали врагами!");
		}
	}

	// ---------- Зелья ----------

	public int GetPotionCount(int i) => _potions[i];

	public void BeginPotion(int index)
	{
		if (!_awaitingPlayer) return;
		if (_potionUsed) { Log("В этом ходу зелье уже применено"); return; }
		if (_potions[index] <= 0) { Log("Зелья закончились"); return; }
		_pendingPotion = index;
		Log($"Выбери отряд для зелья «{PotionNames[index]}» (Esc — отмена)");
		QueueRedraw();
	}

	public void CancelPotion()
	{
		if (_pendingPotion < 0) return;
		_pendingPotion = -1;
		Log("Применение зелья отменено");
		QueueRedraw();
	}

	private void ApplyPotion(int index, Squad s)
	{
		switch (index)
		{
			case 0: s.BridleRounds = 5; ChangeLoyalty(s, 20, "Узда"); break;
			case 1: s.Rage = true; Log($"{s.Name}: Ярость (инициатива ×2,5, урон ×1,5)"); break;
			case 2: s.Haste = true; Log($"{s.Name}: Ускорение на один ход"); break;
			case 3: ChangeLoyalty(s, 40, "Сыворотка"); s.Sluggish = true; Log($"{s.Name}: заторможены"); break;
		}
		_potions[index]--;
		_potionUsed = true;
		_pendingPotion = -1;
		EmitSignal(SignalName.PotionsChanged);
		if (_active != null && _active.Player) EmitCard(_active);
		EmitSignal(SignalName.QueueChanged);
		QueueRedraw();
	}

	private void EmitCard(Squad s)
		=> EmitSignal(SignalName.StackSelected, s.Name, s.Count, Mathf.RoundToInt(s.Initiative), s.Speed, s.Loyalty);

	// ---------- Бой ----------

	private void Damage(Squad s, int dmg)
	{
		s.Hp -= dmg;
		if (s.Player && s.Hp > 0)
		{
			int loss = Mathf.RoundToInt(dmg / (float)s.MaxHp * 20f);
			if (loss > 0) ChangeLoyalty(s, -loss, "потери");
		}
	}

	private void Hit(Squad a, Squad d)
	{
		int dmg = Mathf.RoundToInt(a.Count * a.Damage * a.DamageMul * (d.Defending ? 0.7f : 1f));
		Log($"{a.Name} бьёт {d.Name}: −{dmg}");
		if (a.Player && d.Player) ChangeLoyalty(d, -5, "свои пострадали");
		Damage(d, dmg);
		if (d.Hp > 0)
		{
			int back = Mathf.RoundToInt(d.Count * d.Damage * d.DamageMul * 0.5f * (a.Defending ? 0.7f : 1f));
			Log($"Ответный удар {d.Name}: −{back}");
			Damage(a, back);
		}
	}

	private void AutoTurn()
	{
		if (_active == null) return;
		var me = _active;
		IEnumerable<Squad> pool = me.Player ? _squads.Where(s => s != me) : _squads.Where(s => s.Player);
		var target = pool.OrderBy(s => Distance(me.Col, me.Row, s.Col, s.Row)).FirstOrDefault();
		if (target == null) { EndTurn(); return; }

		if (Distance(me.Col, me.Row, target.Col, target.Row) != 1)
		{
			var best = new Vector2I(me.Col, me.Row);
			int bestD = Distance(me.Col, me.Row, target.Col, target.Row);
			foreach (var c in Reachable(me))
			{
				int d = Distance(c.X, c.Y, target.Col, target.Row);
				if (d < bestD) { bestD = d; best = c; }
			}
			me.Col = best.X;
			me.Row = best.Y;
		}
		if (Distance(me.Col, me.Row, target.Col, target.Row) == 1) Hit(me, target);
		EndTurn();
	}

	private bool TryAttack(Squad a, Squad target)
	{
		if (Distance(a.Col, a.Row, target.Col, target.Row) != 1)
		{
			Vector2I? best = null;
			int bestDist = int.MaxValue;
			foreach (var c in Reachable(a))
			{
				if (Distance(c.X, c.Y, target.Col, target.Row) != 1) continue;
				int d = Distance(a.Col, a.Row, c.X, c.Y);
				if (d < bestDist) { bestDist = d; best = c; }
			}
			if (best == null) return false;
			a.Col = best.Value.X;
			a.Row = best.Value.Y;
		}
		Hit(a, target);
		return true;
	}

	// ---------- Сетка ----------

	private float Radius()
	{
		float byW = Size.X / (Mathf.Sqrt(3f) * (Cols + 0.5f));
		float byH = Size.Y / (1.5f * (Rows - 1) + 2f);
		return Mathf.Min(byW, byH);
	}

	private Vector2 Center(int col, int row)
	{
		float r = Radius();
		float w = Mathf.Sqrt(3f) * r;
		float totalW = w * (Cols + 0.5f);
		float totalH = r * (1.5f * (Rows - 1) + 2f);
		var origin = new Vector2((Size.X - totalW) / 2f, (Size.Y - totalH) / 2f);
		return origin + new Vector2(w * (col + 0.5f + 0.5f * (row & 1)), r + 1.5f * r * row);
	}

	private static Vector2[] Hex(Vector2 c, float r)
	{
		var pts = new Vector2[7];
		for (int i = 0; i < 6; i++)
		{
			float a = Mathf.DegToRad(60f * i - 30f);
			pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
		}
		pts[6] = pts[0];
		return pts;
	}

	private static int Distance(int c1, int r1, int c2, int r2)
	{
		int x1 = c1 - (r1 - (r1 & 1)) / 2, z1 = r1, y1 = -x1 - z1;
		int x2 = c2 - (r2 - (r2 & 1)) / 2, z2 = r2, y2 = -x2 - z2;
		return Mathf.Max(Mathf.Abs(x1 - x2), Mathf.Max(Mathf.Abs(y1 - y2), Mathf.Abs(z1 - z2)));
	}

	private Squad SquadAt(Vector2I cell)
	{
		foreach (var s in _squads)
			if (s.Col == cell.X && s.Row == cell.Y) return s;
		return null;
	}

	private HashSet<Vector2I> Reachable(Squad who)
	{
		var set = new HashSet<Vector2I>();
		if (who == null) return set;
		for (int row = 0; row < Rows; row++)
			for (int col = 0; col < Cols; col++)
			{
				var cell = new Vector2I(col, row);
				if (Distance(who.Col, who.Row, col, row) <= who.Speed && SquadAt(cell) == null)
					set.Add(cell);
			}
		return set;
	}

	private Vector2I CellAt(Vector2 pos)
	{
		float r = Radius();
		for (int row = 0; row < Rows; row++)
			for (int col = 0; col < Cols; col++)
				if (Center(col, row).DistanceTo(pos) < r * 0.9f) return new Vector2I(col, row);
		return new Vector2I(-1, -1);
	}

	public override void _Draw()
	{
		float r = Radius();
		var reach = _awaitingPlayer ? Reachable(_active) : new HashSet<Vector2I>();
		var border = new Color("4a3b2a");
		var gold = new Color("c9a35a");

		for (int row = 0; row < Rows; row++)
			for (int col = 0; col < Cols; col++)
			{
				var cell = new Vector2I(col, row);
				var pts = Hex(Center(col, row), r * 0.96f);
				Color fill = new Color("1a1510");
				if (reach.Contains(cell)) fill = new Color(gold.R, gold.G, gold.B, 0.25f);
				if (cell == _hover) fill = fill.Lightened(0.2f);
				DrawColoredPolygon(pts[..6], fill);
				DrawPolyline(pts, border, 1.5f);
			}

		var font = ThemeDB.FallbackFont;
		int fontSize = Mathf.Max(10, (int)(r * 0.6f));
		foreach (var s in _squads)
		{
			var c = Center(s.Col, s.Row);
			DrawCircle(c, r * 0.68f, s.Player ? new Color("6fae8b") : new Color("b5493b"));
			if (s.Player && s.Stage == 1) DrawArc(c, r * 0.74f, 0f, Mathf.Tau, 32, new Color("e0c341"), 2.5f);
			if (s.Player && s.Stage == 2) DrawArc(c, r * 0.74f, 0f, Mathf.Tau, 32, new Color("e0503b"), 2.5f);
			if (s == _active) DrawArc(c, r * 0.84f, 0f, Mathf.Tau, 32, gold, 3f);
			if (_pendingPotion >= 0 && s.Player) DrawArc(c, r * 0.92f, 0f, Mathf.Tau, 32, new Color("7dd3f0"), 2f);
			if (s.Rage) DrawCircle(c + new Vector2(r * 0.5f, -r * 0.5f), r * 0.16f, new Color("e0503b"));
			if (s.Haste) DrawCircle(c + new Vector2(-r * 0.5f, -r * 0.5f), r * 0.16f, new Color("e0c341"));
			if (s.Sluggish) DrawCircle(c + new Vector2(0f, -r * 0.62f), r * 0.16f, new Color("9a6bd6"));
			DrawString(font, c + new Vector2(-r, fontSize * 0.35f), s.Count.ToString(),
				HorizontalAlignment.Center, r * 2f, fontSize,
				s.Player ? new Color("14100d") : new Color("f3e8cf"));
		}
	}

	public override void _GuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseMotion motion)
		{
			_hover = CellAt(motion.Position);
			QueueRedraw();
		}
		else if (@event is InputEventMouseButton button && button.Pressed && button.ButtonIndex == MouseButton.Left)
		{
			if (!_awaitingPlayer) return;
			var cell = CellAt(button.Position);
			var target = SquadAt(cell);

			if (_pendingPotion >= 0)
			{
				if (target != null && target.Player) ApplyPotion(_pendingPotion, target);
				else CancelPotion();
				return;
			}

			if (target != null && !target.Player)
			{
				if (TryAttack(_active, target)) EndTurn();
			}
			else if (target == null && Reachable(_active).Contains(cell))
			{
				_active.Col = cell.X;
				_active.Row = cell.Y;
				EndTurn();
			}
		}
	}
}
