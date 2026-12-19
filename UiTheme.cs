using Godot;

public static class UiTheme
{
	public static StyleBoxFlat Box(Color bg, Color border, int radius = 6, int pad = 14)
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

	public static Theme Build()
	{
		var text = new Color("e8dcc0");
		var border = new Color("4a3b2a");
		var gold = new Color("c9a35a");
		var theme = new Theme();

		theme.SetStylebox("panel", "PanelContainer", Box(new Color("211a14"), border));
		theme.SetStylebox("normal", "Button", Box(new Color("2a2118"), border, 4, 10));
		theme.SetStylebox("hover", "Button", Box(new Color("3a2e22"), gold, 4, 10));
		theme.SetStylebox("pressed", "Button", Box(new Color("14100d"), gold, 4, 10));
		theme.SetStylebox("disabled", "Button", Box(new Color("1a1510"), border, 4, 10));
		theme.SetColor("font_color", "Button", text);
		theme.SetColor("font_hover_color", "Button", new Color("ffffff"));
		theme.SetColor("font_disabled_color", "Button", new Color("6b5f4e"));
		theme.SetFontSize("font_size", "Button", 15);
		theme.SetColor("font_color", "Label", text);
		theme.SetFontSize("font_size", "Label", 14);
		theme.SetConstant("separation", "VBoxContainer", 12);
		theme.SetConstant("separation", "HBoxContainer", 12);
		return theme;
	}
}
