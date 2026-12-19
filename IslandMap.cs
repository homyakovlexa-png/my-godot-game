using System;
using System.Globalization;
using Godot;

public partial class IslandMap : Control
{
	public event Action<int> CountySelected;

	private record Region(string Name, string Color, Vector2[] Pts, Vector2 Label);

	private static Vector2[] P(string s)
	{
		var parts = s.Split(' ');
		var pts = new Vector2[parts.Length];
		for (int i = 0; i < parts.Length; i++)
		{
			var xy = parts[i].Split(',');
			pts[i] = new Vector2(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
		}
		return pts;
	}

	private static readonly Region[] Regions =
	{
		new("Норвик", "5b6068", P("30,180 45,120 80,70 150,50 230,40 205,105 160,140"), new Vector2(105, 100)),
		new("Дрейкфорд", "7d5a45", P("230,40 300,70 345,140 352,180 270,200 190,215 160,140 205,105"), new Vector2(272, 150)),
		new("Мервуд", "4c5b66", P("30,180 160,140 190,215 130,250 48,285 35,250"), new Vector2(90, 205)),
		new("Блэкфен", "44604f", P("190,215 270,200 352,180 360,220 352,255 310,262 260,285 200,275"), new Vector2(275, 245)),
		new("Сольхейвен", "8a6a3c", P("190,215 200,275 205,320 210,365 130,355 70,320 48,285 130,250"), new Vector2(120, 305)),
		new("Эшмур", "6a6f4c", P("200,275 260,285 310,262 352,255 340,290 290,340 210,365 205,320"), new Vector2(285, 345)),
	};

	private float Scale => Mathf.Min(Size.X / 380f, Size.Y / 400f);
	private Vector2 Origin => (Size - new Vector2(380, 400) * Scale) / 2f;
	private Vector2 ToScreen(Vector2 p) => Origin + p * Scale;

	public override void _Ready()
	{
		Resized += QueueRedraw;
	}

	public override void _Draw()
	{
		DrawRect(new Rect2(Vector2.Zero, Size), new Color("1a1510"));
		var font = ThemeDB.FallbackFont;

		foreach (var r in Regions)
		{
			var pts = new Vector2[r.Pts.Length];
			for (int i = 0; i < pts.Length; i++) pts[i] = ToScreen(r.Pts[i]);
			DrawColoredPolygon(pts, new Color(r.Color));
			var closed = new Vector2[pts.Length + 1];
			pts.CopyTo(closed, 0);
			closed[pts.Length] = pts[0];
			DrawPolyline(closed, new Color("14100d"), 2f);
		}
		foreach (var r in Regions)
			DrawString(font, ToScreen(r.Label) + new Vector2(-60, 5), r.Name, HorizontalAlignment.Center, 120,
				Mathf.Max(10, (int)(13 * Scale)), new Color(0.91f, 0.86f, 0.75f, 0.85f));

		for (int i = 0; i < GameState.Counties.Count; i++)
		{
			var c = GameState.Counties[i];
			var p = ToScreen(c.Pos);
			float rad = 7f * Scale;
			Color fill = GameState.IsDone(i) ? new Color("6fae8b")
					   : GameState.IsAvailable(i) ? new Color("c9a35a")
					   : new Color("3a3329");
			if (c.Castle)
			{
				var rect = new Rect2(p - new Vector2(rad, rad), new Vector2(rad * 2, rad * 2));
				DrawRect(rect, fill);
				DrawRect(rect, new Color("14100d"), false, 2f);
			}
			else
			{
				DrawCircle(p, rad, fill);
				DrawArc(p, rad, 0f, Mathf.Tau, 24, new Color("14100d"), 2f);
			}
			if (i == GameState.Selected)
				DrawArc(p, rad * 1.9f, 0f, Mathf.Tau, 32, new Color("c9a35a"), 2.5f);
		}
	}

	public override void _GuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton b && b.Pressed && b.ButtonIndex == MouseButton.Left)
		{
			int best = -1;
			float bestDist = 16f;
			for (int i = 0; i < GameState.Counties.Count; i++)
			{
				float d = ToScreen(GameState.Counties[i].Pos).DistanceTo(b.Position);
				if (d < bestDist) { bestDist = d; best = i; }
			}
			if (best >= 0)
			{
				GameState.Selected = best;
				QueueRedraw();
				CountySelected?.Invoke(best);
			}
		}
	}
}
