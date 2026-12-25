using System;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>Chooses how much of a burial provision goes to the tombs. The right button and the cancel button close it.</summary>
public partial class BurialDialog : Control
{
	private const int Texts = 199, Amount = 4, All = 5, Send = 6, Raise = 8, Lower = 9, Title = 10;

	/// <summary>Something was sent.</summary>
	public event Action Sent;

	private CityLife _life;
	private int _resource, _loads;

	public void Open(CityLife life, int resource)
	{
		(_life, _resource) = (life, resource);
		GetNode<TextureRect>("%Icon").Texture = CommerceReport.IconOf(resource);
		GetNode<Label>("%Title").Text = Text(Title);
		SetUp("%All", All, () => Choose(int.MaxValue));
		SetUp("%Raise", Raise, () => Choose(_loads + 1));
		SetUp("%Lower", Lower, () => Choose(_loads - 1));
		var send = GetNode<Button>("%Send");
		send.Text     = Text(Send);
		send.Pressed += () =>
		{
			if (_life.Bury(_resource, _loads)) Sent?.Invoke();
			QueueFree();
		};
		var cancel = GetNode<Button>("%Cancel");
		cancel.Text     = GameText.Get(13, 4, "Cancel");
		cancel.Pressed += QueueFree;
		Choose(0);
	}

	private void SetUp(string path, int text, Action run)
	{
		var button = GetNode<Button>(path);
		button.Text     = Text(text);
		button.Pressed += run;
	}

	private void Choose(int loads)
	{
		_loads = Math.Clamp(loads, 0, _life.MostToBury(_resource));
		GetNode<Label>("%Amount").Text = $"{Text(Amount)} {(MonumentsReport.IsByLoad(_resource) ? _loads : _loads * 100)}";
	}

	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
