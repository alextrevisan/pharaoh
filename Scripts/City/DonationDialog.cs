using System;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>Chooses how much of the savings goes to the city.</summary>
public partial class DonationDialog : FamilyDialog
{
	private const int Step = 10;
	private static readonly int[] Amounts = [0, 500, 2000, 5000, int.MaxValue];

	private int _amount;

	protected override void Show(Family family)
	{
		this.Write("%Title", Texts[16]);
		this.Write("%Name", Texts[17]);
		var buttons = GetNode("%Amounts").GetChildren();
		for (int i = 0; i < buttons.Count; i++)
		{
			int amount = Amounts[i];
			var button = (Button)buttons[i];
			button.Text     = amount == int.MaxValue ? Texts[19] : amount.ToString();
			button.TooltipText = Tip(102);
			button.Pressed += () => Choose(amount);
		}
		foreach (string arrow in new[] { "%Lower", "%Raise" }) GetNode<Control>(arrow).TooltipText = Tip(103);
		GetNode<BaseButton>("%Lower").Pressed += () => Choose(_amount - Step);
		GetNode<BaseButton>("%Raise").Pressed += () => Choose(_amount + Step);

		var give = GetNode<Button>("%Give");
		give.Text     = Texts[18];
		give.TooltipText = Tip(101);
		give.Pressed += () =>
		{
			family.Donate(_amount);
			Finish();
		};
		Choose(0);

		void Choose(int amount)
		{
			_amount = Math.Clamp(amount, 0, Math.Max(0, family.Savings));
			this.Write("%Amount", _amount.ToString());
		}
	}
}
