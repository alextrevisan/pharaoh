using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>All that the city tells the player: the news, which open one at a time, and what is only said at the top.</summary>
/// <param name="screen">The interface, which has the buttons of the messages and the place of the warnings.</param>
internal sealed class CityMessages(Control screen, CityWindows windows)
{
	private const float WarningSeconds = 8, AlertSeconds = 20;
	private const int MostAlerts = 5;
	private const int YearsOfMessages = 5;

	/// <summary>The player wants to see a cell of the city.</summary>
	public event Action<Vector2I> Visited;
	public event Action<int> OverseerAsked;
	/// <summary>The player sends what a request asks for.</summary>
	public event Action<ScenarioEvent> SendAsked;

	/// <summary>There are news that did not open yet.</summary>
	public bool HasNews => _news.Count > 0;

	private readonly Queue<Action> _news = new();
	private readonly List<Plaque> _alerts = [];
	private SavedCity _city;
	private CityLife _life;
	private Texture2D _quietMessages;
	private Label _count; // how many messages, over their button
	private Plaque _plaque; // of who waits for orders
	private int _nextTrouble; // in the list of trouble spots

	/// <summary>The city the messages are about.</summary>
	public void Report(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		ShowUnread();
	}

	/// <summary>Opens the next of the news, if nothing is open.</summary>
	public void OpenNext()
	{
		if (!windows.IsOpen && _news.TryDequeue(out var open)) open();
	}

	/// <summary>Does something after the player reads the news that are waiting.</summary>
	public void AfterNews(Action next) => _news.Enqueue(next);

	/// <summary>Warning at the top of the city, which goes away by itself.</summary>
	public void Warn(string text)
	{
		if (SettingsManager.Instance.ShowsWarnings) ShowWarning(text);
	}

	public Plaque ShowWarning(string text, float seconds = WarningSeconds)
	{
		var warning = GD.Load<PackedScene>("res://Ui/plaque.tscn").Instantiate<Plaque>();
		screen.GetNode<Control>("%Warnings").AddChild(warning);
		warning.Text = text;
		warning.CreateTween().TweenCallback(Callable.From(warning.QueueFree)).SetDelay(seconds);
		return warning;
	}

	/// <summary>Sends away the banners that only say something, and not the messages that wait for a click or who waits for orders.</summary>
	public void DismissWarnings()
	{
		foreach (var plaque in screen.GetNode("%Warnings").GetChildren().OfType<Plaque>())
			if (plaque != _plaque && !_alerts.Contains(plaque)) plaque.QueueFree();
	}

	/// <summary>The lessons stay, to be read again.</summary>
	public void DeleteOldMessages()
	{
		_city.Messages.DeleteOld(YearsOfMessages, message => MessageWindow.KindOf(message.Number) == TextKind.Lesson);
		ShowUnread();
	}

	/// <summary>Opens a message when nothing else is open or, if the player prefers, only says its title until they click on it.</summary>
	private void Offer(StoredMessage? message, Action open)
	{
		if (!SettingsManager.Instance.AlertsOnly || message is not { } kept || MessageWindow.TitleOf(kept, _city) is not { Length: > 0 } title)
		{
			_news.Enqueue(open);
			return;
		}
		_alerts.RemoveAll(each => !GodotObject.IsInstanceValid(each) || each.IsQueuedForDeletion());
		if (_alerts.Count == MostAlerts)
		{
			_alerts[0].QueueFree(); // it is still in the list of messages
			_alerts.RemoveAt(0);
		}
		var alert = ShowWarning(title.Trim(), AlertSeconds);
		_alerts.Add(alert);
		alert.MouseFilter             = Control.MouseFilterEnum.Stop;
		alert.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
		alert.GuiInput += @event =>
		{
			if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right, Pressed: true } click) return;
			alert.AcceptEvent();
			if (alert.IsQueuedForDeletion()) return;
			alert.QueueFree();
			if (click.ButtonIndex == MouseButton.Left) _news.Enqueue(open);
		};
	}

	/// <summary>Names who waits for the player to choose where it goes, or nobody if it is null.</summary>
	public void ShowChosen(string name)
	{
		_plaque?.QueueFree();
		_plaque = null;
		if (name == null) return;
		_plaque = GD.Load<PackedScene>("res://Ui/plaque.tscn").Instantiate<Plaque>();
		screen.GetNode<Control>("%Warnings").AddChild(_plaque);
		_plaque.Text = name;
	}

	/// <summary>Explains what is new in one of the first missions, when it starts.</summary>
	public void Introduce(int mission)
	{
		const int first = 249, second = 241, last = 8;
		if (mission is >= 0 and <= last) OpenLesson(mission == 0 ? first : second + mission - 1);
	}

	/// <summary>Explains what the mission has just allowed.</summary>
	public void Teach(Lesson lesson) => OpenLesson(lesson switch
	{
		Lesson.Gods  => 258,
		Lesson.Entertainment => 240,
		Lesson.Health => 250,
		Lesson.Industry => 259,
		Lesson.Beautification => 256,
		Lesson.Education => 254,
		Lesson.Trade => 260,
		Lesson.Monuments => 283,
		Lesson.Fire  => 252,
		Lesson.Food  => 239,
		Lesson.Water => 255,
		_            => 253,
	});

	/// <summary>Tells that a building of this type was lost, or that its people died.</summary>
	public void Tell(Disaster disaster, int type, (int X, int Y) at, SavedCity city)
	{
		int message = disaster switch
		{
			Disaster.Fire     => 111,
			Disaster.Collapse => 112,
			Disaster.Disease  => 326,
			Disaster.Plague   => 327,
			_                 => 328,
		};
		var kept = Keep(_city.Messages.Add(message, type, at));
		if (IsOnlyAtTop(Banner.For(message))) return;
		string date = DateOf(city), place = GameText.Get(28, type, string.Empty);
		if (disaster is Disaster.Fire or Disaster.Collapse)
		{
			if (SettingsManager.Instance.AlertsOnly) Offer(kept, Open);
			else if (!windows.IsOpen && !HasNews) Open(); // one at a time, and the others are in the list
		}
		else Offer(kept, Open);

		void Open()
		{
			MarkRead(kept);
			var window = MessageWindow.Open(windows.Place, message);
			window.ShowEvent(date, place);
			AddLinks(window, kept);
		}
	}

	/// <summary>Tells what the scenario had happen. The news wait for one another.</summary>
	public void Tell(EventNews news)
	{
		string date = DateOf(_city);
		var kept = Keep(_city.Messages.Add(news, EventTexts.Phrases));
		if (news.Answers == GiftAnswer.None && IsOnlyAtTop(Banner.For(news))) return;
		Offer(news.Answers == GiftAnswer.None ? kept : null, () =>
		{
			MarkRead(kept);
			AddLinks(MessageWindow.OpenNews(windows.Place, MessageLog.NumberOf(news), EventTexts.TitleOf(news), date, EventTexts.TextOf(news), news.Answers, answer => _life.Commands.Answer(news.Event, answer)), kept);
		});
	}

	/// <summary>Tells something with a message of the game, such as what a god did.</summary>
	public void Announce(int message) => Announce(message, null);

	/// <summary>The same, about something in a place of the city.</summary>
	public void Announce(int message, (int X, int Y)? at) => Announce(message, at, 0);

	private void Announce(int message, (int X, int Y)? at, int request)
	{
		string date = DateOf(_city);
		var kept = Keep(_city.Messages.Add(message, request, at));
		if (IsOnlyAtTop(Banner.For(message))) return;
		Offer(kept, () =>
		{
			MarkRead(kept);
			// It may have been sent while the message waited to open.
			if (MessageLog.TellsReady(message) && kept is { } ready && _city.Messages.RequestOf(ready) is null) return;
			var window = MessageWindow.Open(windows.Place, message);
			window.ShowEvent(date, string.Empty);
			AddLinks(window, kept);
		});
	}

	private void OpenLesson(int message)
	{
		MarkRead(Keep(_city.Messages.Add(message)));
		MessageWindow.Open(windows.Place, message);
	}

	/// <summary>All the messages that came, to read them again.</summary>
	public void OpenList()
	{
		if (_city == null) return;
		MessageList.Open(windows.Place, _city, message =>
		{
			MarkRead(message);
			AddLinks(MessageWindow.Open(windows.Place, message, _city), message);
		}).TreeExited += ShowUnread;
	}

	private StoredMessage? Keep(StoredMessage? message)
	{
		ShowUnread();
		return message;
	}

	private void MarkRead(StoredMessage? message)
	{
		if (message is { } kept) kept.IsRead = true;
		ShowUnread();
	}

	private IReadOnlyList<(int X, int Y)> TroubleSpots => _city.Messages.Spots(message => MessageWindow.IsAboutPlace(message.Number));

	/// <summary>Each time, shows the next place where there was trouble since the last year.</summary>
	public void GoToTrouble()
	{
		if (_city == null) return;
		var spots = TroubleSpots;
		if (spots.Count == 0) return;
		if (_nextTrouble >= spots.Count) _nextTrouble = 0;
		var (x, y) = spots[_nextTrouble++];
		Visited?.Invoke(new Vector2I(x, y));
	}

	/// <summary>The message may lead to where it happened and to an overseer, and send what a request asks for.</summary>
	private void AddLinks(MessageWindow window, StoredMessage? message)
	{
		window.OverseerAsked += overseer =>
		{
			windows.CloseAll();
			OverseerAsked?.Invoke(overseer);
		};
		if (SettingsManager.Instance.SendsFromMessages && message is { } about && _city.Messages.RequestOf(about) is { } request && _life.Records.CanAnswer(request))
			window.OfferToSend(request, () => SendAsked?.Invoke(request));
		if (message is not { } kept || !MessageWindow.IsAboutPlace(kept.Number) || _city.Messages.PlaceOf(kept) is null) return;
		window.OfferSite(() => _city.Messages.PlaceOf(kept) is { } at ? new Vector2I(at.X, at.Y) : null, cell =>
		{
			// The list of messages may be open under it.
			windows.CloseAll();
			Visited?.Invoke(cell);
		});
	}

	/// <summary>The button stays lit while there are messages to read, and tells how many there are, read or not.</summary>
	private void ShowUnread()
	{
		if (!screen.IsInsideTree()) return;
		var button = screen.GetNode<TextureButton>("%Messages");
		_quietMessages ??= button.TextureNormal;
		button.TextureNormal = _city.Messages.HasUnread ? button.TextureHover : _quietMessages;
		if (_count == null)
		{
			_count = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
			button.AddChild(_count);
			_count.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
			_count.AddThemeFontOverride("font", GD.Load<Font>("vfs://Pharaoh_Fonts.sg3/SmallShaded.fnt"));
		}
		int kept = _city.Messages.All.Count;
		(_count.Text, _count.Visible, button.Disabled) = (kept.ToString(), kept > 0, kept == 0);
		screen.GetNode<BaseButton>("%Mission").Disabled = !_city.HasMission;
		screen.GetNode<BaseButton>("%Trouble").Disabled = TroubleSpots.Count == 0;
	}

	/// <summary>Tells that a request can be answered now.</summary>
	public void TellReady(ScenarioEvent request)
	{
		if (request.Item == EventItems.Deben)
		{
			Announce(Banner.EnoughDeben, null, request.Number);
			return;
		}
		bool isOnlyAtTop = SettingsManager.Instance.OnlyAtTop.HasFlag(PopupKind.Compliance);
		Announce(Banner.EnoughGoods, null, request.Number);
		if (isOnlyAtTop) _life.Commands.Answer(request);
	}

	/// <summary>Whether the player has it said at the top of the city only, which this does.</summary>
	private bool IsOnlyAtTop(Banner? banner)
	{
		if (banner is not { } known || !SettingsManager.Instance.OnlyAtTop.HasFlag(known.Kind)) return false;
		Warn(GameText.Get(19, known.Line, string.Empty));
		return true;
	}

	private static string DateOf(SavedCity city) => $"{GameText.Get(25, city.CurrentMonth, string.Empty)}  {ScenarioText.Year(city.CurrentYear)}";
}
