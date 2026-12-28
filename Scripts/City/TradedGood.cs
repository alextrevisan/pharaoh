using System;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>A resource that a city of the kingdom sells or buys, with marks that tell how much of it. With an open route, also what was traded in the year.</summary>
public static class TradedGood
{
	private const int Texts = 47, Of = 12, FirstQuotaMark = 2032, SmallQuota = 15, MediumQuota = 25;

	/// <param name="commerce">That of the city of the player.</param>
	/// <param name="city">Who trades it.</param>
	/// <param name="resource">What is traded.</param>
	/// <param name="width">Least width of a good with an open route.</param>
	/// <param name="gap">Between the marks and the amounts.</param>
	/// <param name="ask">What a click on a good with an open route does.</param>
	public static Control Create(Commerce commerce, TradeCity city, int resource, float width, int gap, Action<int> ask)
	{
		int quota = commerce.QuotaOf(city, resource);
		var icon  = new HBoxContainer { Name = $"Good{resource}", TooltipText = CommerceReport.NameOf(resource) };
		if (SettingsManager.Instance.ListsPartners)
		{
			var (buyer, seller) = commerce.PriceOf(resource);
			icon.TooltipText += city.Sells(resource) ? "\n" + GameText.Own("You pay {0}", buyer) : "\n" + GameText.Own("You receive {0}", seller);
		}
		icon.AddThemeConstantOverride("separation", 0);
		icon.AddChild(Picture(CommerceReport.IconOf(resource)));
		icon.AddChild(Picture(GD.Load<Texture2D>($"vfs://Pharaoh_General.sg3/{FirstQuotaMark + (quota > MediumQuota ? 2 : quota > SmallQuota ? 1 : 0)}.png")));
		if (!city.IsOpen) return icon;

		var line = new HBoxContainer { Name = icon.Name, CustomMinimumSize = new Vector2(width, 20), TooltipText = icon.TooltipText, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
		icon.MouseFilter = Control.MouseFilterEnum.Pass;
		icon.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
		line.AddThemeConstantOverride("separation", gap);
		line.AddChild(icon);
		line.AddChild(new Label
		{
			Text = $"{commerce.TradedWith(city, resource) * Commerce.Load} {GameText.Get(Texts, Of, string.Empty).Trim()} {quota * Commerce.Load}",
			ThemeTypeVariation = "SmallLabel",
		});
		line.GuiInput += @event =>
		{
			if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }) ask(resource);
		};
		return line;
	}

	private static TextureRect Picture(Texture2D texture) =>
		new() { Texture = texture, StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Ignore };
}
