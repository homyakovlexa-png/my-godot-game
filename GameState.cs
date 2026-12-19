using System.Collections.Generic;
using Godot;

public record SquadDef(string Name, int Count, int Col, int Row);
public class County
{
	public string Name = "";
	public string Region = "";
	public Vector2 Pos;
	public bool Castle;
	public bool Playable;
	public string Goal = "";
	public string Enemy = "";
	public string Reward = "";
	public SquadDef[] PlayerArmy = System.Array.Empty<SquadDef>();
	public SquadDef[] EnemyArmy = System.Array.Empty<SquadDef>();
}

public class ArmyStack
{
	public string Name = "";
	public int Hp, MaxHp, Loyalty;
}
public static class GameState
{
	public static readonly HashSet<int> Done = new();
	public static int Selected = 0;
	public static readonly Dictionary<string, (int Init, int Speed, int Dmg)> Units = new()
	{
		["Крестьяне"] = (9,6,1),
		["Лучники"] = (10,6,2),
		["Ополченцы"] = (9,6,2),
		["Копейщики"] = (9, 5,3),
		["Булавоносцы"] = (7,5,8),
	};
	public static readonly List<County> Counties = new();
	public static readonly List<ArmyStack> Army = new()
	{
		new ArmyStack { Name = "Ополченцы", Hp = 120, MaxHp = 120, Loyalty = 80 },
		new ArmyStack { Name = "Крестьяне", Hp = 200, MaxHp = 200, Loyalty = 80 },
		new ArmyStack { Name = "Лучники", Hp = 100, MaxHp = 100, Loyalty = 80 },
	};

	public static readonly int[] Potions = { 3, 2, 1, 1 };
	public const int MaxActions = 5;
	public static int Actions = 5;
	public static readonly string[] PotionNames = { "Узда", "Ярость", "Ускорение", "Сыворотка" };
	public static readonly Dictionary<string, int> Bodies = new();
	public static string Journal = "";

	public static readonly Dictionary<string, int> Ingredients = new()
	{
		["Вереск"] = 6,
		["Могильный мох"] = 4,
		["Красный лишайник"] = 4,
		["Костная мука"] = 3,
	};

	// Скрытые качества: Покорность, Ярость, Бодрость, Яд. Игрок их не видит.
	public static readonly Dictionary<string, int[]> Qualities = new()
	{
		["Вереск"] = new[] { 2, 0, 1, 0 },
		["Могильный мох"] = new[] { 0, 0, 3, 1 },
		["Красный лишайник"] = new[] { 0, 2, 1, 0 },
		["Костная мука"] = new[] { 3, 0, 0, 1 },
	};

	public static void Raise(string name, int count)
	{
		var existing = Army.Find(a => a.Name == name);
		if (existing != null) { existing.Hp += count * 10; existing.MaxHp += count * 10; }
		else Army.Add(new ArmyStack { Name = name, Hp = count * 10, MaxHp = count * 10, Loyalty = 70 });
	}

	static GameState()
	{
		Counties.Add(new County { Name = "Заброшенная ферма", Region = "Эшмур", Pos = new Vector2(230, 305), Playable = true,
			Goal = "Отбить ферму у ополчения", Enemy = "Крестьяне и лучники", Reward = "40 золота, вереск" });
		Counties.Add(new County { Name = "Брошенная деревня", Region = "Эшмур", Pos = new Vector2(268, 322), Playable = true,
			Goal = "Захватить деревню и найти кладбище", Enemy = "Ополчение", Reward = "60 золота, могильный мох" });
		Counties.Add(new County { Name = "Туманный перевал", Region = "Эшмур", Pos = new Vector2(300, 296), Playable = true,
			Goal = "Пройти перевал и разбить заставу", Enemy = "Копейщики и лучники", Reward = "80 золота, красный лишайник" });
		Counties.Add(new County { Name = "Эшмур Холл", Region = "Эшмур", Pos = new Vector2(330, 274), Castle = true, Playable = true,
			Goal = "Взять замок Лукана", Enemy = "Отряды Лукана и булавоносцы", Reward = "120 золота, костная мука" });

		var locked = new (float, float, bool)[]
		{
			(110, 300, false), (150, 325, false), (165, 285, false), (180, 252, true),
			(228, 236, false), (275, 228, false), (320, 222, false), (335, 204, true),
			(70, 215, false), (110, 185, false), (125, 235, false), (75, 255, false), (150, 172, true),
			(240, 72, false), (280, 96, false), (310, 122, false), (255, 125, false), (225, 165, false), (290, 160, true),
			(60, 150, false), (95, 125, false), (125, 95, false), (170, 78, false), (190, 112, true),
		};
		foreach (var (x, y, castle) in locked)
			Counties.Add(new County { Name = "Закрыто", Region = "—", Pos = new Vector2(x, y), Castle = castle });
		Counties[0].PlayerArmy = new[] { new SquadDef("Ополченцы", 12, 1, 3), new SquadDef("Крестьяне", 20, 1, 5), new SquadDef("Лучники", 10, 1, 7) };
		Counties[0].EnemyArmy = new[] { new SquadDef("Крестьяне", 14, 9, 3), new SquadDef("Лучники", 8, 10, 5) };

		Counties[1].PlayerArmy = new[] { new SquadDef("Ополченцы", 12, 1, 3), new SquadDef("Крестьяне", 25, 1, 5), new SquadDef("Лучники", 14, 1, 7) };
		Counties[1].EnemyArmy = new[] { new SquadDef("Крестьяне", 20, 9, 3), new SquadDef("Лучники", 12, 10, 5), new SquadDef("Крестьяне", 10, 9, 7) };

		Counties[2].PlayerArmy = new[] { new SquadDef("Копейщики", 8, 1, 1), new SquadDef("Ополченцы", 12, 1, 3), new SquadDef("Крестьяне", 25, 1, 5), new SquadDef("Лучники", 16, 1, 7) };
		Counties[2].EnemyArmy = new[] { new SquadDef("Копейщики", 10, 9, 3), new SquadDef("Лучники", 12, 10, 5), new SquadDef("Крестьяне", 16, 9, 7) };

		Counties[3].PlayerArmy = new[] { new SquadDef("Копейщики", 12, 1, 1), new SquadDef("Ополченцы", 10, 1, 3), new SquadDef("Крестьяне", 25, 1, 5), new SquadDef("Лучники", 18, 1, 7) };
		Counties[3].EnemyArmy = new[] { new SquadDef("Булавоносцы", 6, 9, 3), new SquadDef("Копейщики", 12, 10, 5), new SquadDef("Лучники", 14, 9, 7), new SquadDef("Крестьяне", 18, 10, 1) };
	}

	public static bool IsDone(int i) => Done.Contains(i);
	public static bool IsAvailable(int i) => Counties[i].Playable && (i == 0 || Done.Contains(i - 1));
}
