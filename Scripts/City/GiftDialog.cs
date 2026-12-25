using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>Chooses a gift to Egypt, which costs part of the savings.</summary>
public partial class GiftDialog : FamilyDialog
{
	private const int FirstName = 51, FirstSize = 63, FirstOrder = 66, NamesPerSize = 4;
	private const int Units = 8;

	private GiftSize _size = GiftSize.Modest;

	protected override void Show(Family family)
	{
		Write("%Title", Text(69));
		Write("%Since", $"{Text(50)}  {family.MonthsSinceGift} {GameText.Get(Units, family.MonthsSinceGift == 1 ? 4 : 5, "Months")}");
		Write("%TooPoor", Text(70));
		var sizes = Enum.GetValues<GiftSize>();
		GetNode<CanvasItem>("%TooPoor").Visible = !sizes.Any(family.CanSend);

		var send = GetNode<Button>("%Send");
		send.Visible = family.CanSend(_size);
		send.Text    = Text(FirstOrder + (int)_size);
		var rows = GetNode("%Sizes").GetChildren();
		foreach (var size in sizes)
		{
			var row = (Button)rows[(int)size];
			row.Visible = family.CanSend(size);
			row.GetNode<Label>("Size").Text = Text(FirstSize + (int)size);
			row.GetNode<Label>("Name").Text = Text(FirstName + (int)size * NamesPerSize + family.NameOf(size)) + $"  {Deben(family.CostOf(size))}";
			row.Pressed += () =>
			{
				_size     = size;
				send.Text = Text(FirstOrder + (int)size);
			};
		}
		send.Pressed += () =>
		{
			family.Send(_size);
			Finish();
		};
	}
}
