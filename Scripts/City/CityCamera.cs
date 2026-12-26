using System;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>
/// Moves the city view with the arrow keys, with the mouse at the window edge or by dragging with the right
/// or middle button, never leaving <see cref="Bounds"/>. The mouse wheel changes the map scale.
/// </summary>
public partial class CityCamera : Camera2D
{
	private const float Speed      = 900; // pixels per second
	private const float EdgeMargin = 5;

	private static readonly float[] Scales = [0.5f, 0.75f, 1, 1.5f, 2, 3];

	private int _scale = Array.IndexOf(Scales, 1f);
	private Vector2 _exact; // the actual position is rounded, so the original pixels do not shimmer
	private bool _mouseInside;

	private Rect2 _area;

	public event Action Moved;

	public Rect2 Bounds { get; set; }

	/// <summary>What is in view, in city coordinates.</summary>
	public Rect2 View => new(Position - Half, Half * 2);

	private Vector2 Half => _area.Size / Zoom / 2;

	/// <summary>Changes the part of the window that shows the city, without moving the corner of the view.</summary>
	public void SetArea(Rect2 area)
	{
		var corner = View.Position;
		_area = area;
		CenterOnArea();
		MoveCornerTo(corner);
	}

	public void MoveCornerTo(Vector2 corner) => MoveTo(corner + Half);

	/// <summary>Zooms in (1) or out (-1) one level, keeping what is under the window point in place.</summary>
	public void ChangeScale(int step, Vector2 at)
	{
		int scale = Math.Clamp(_scale + step, 0, Scales.Length - 1);
		if (scale == _scale) return;

		var fromCenter = at - _area.GetCenter();
		var under      = _exact + fromCenter / Zoom;
		_scale = scale;
		Zoom   = Vector2.One * Scales[scale];
		CenterOnArea();
		MoveTo(under - fromCenter / Zoom);
	}

	private void CenterOnArea() => Offset = (GetViewportRect().GetCenter() - _area.GetCenter()) / Zoom;

	public override void _Notification(int what)
	{
		if (what == NotificationWMMouseExit || what == NotificationApplicationFocusOut) _mouseInside = false;
	}

	public override void _Process(double delta)
	{
		var direction = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down") + EdgeDirection();
		if (direction != Vector2.Zero) MoveTo(_exact + direction.LimitLength() * Speed * SettingsManager.Instance.ScrollSpeed / 100 * (float)delta / Zoom);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel
			&& GetViewport().GuiGetHoveredControl() is null or CityHover) // the interface lets the wheel through, even where it stops the clicks
			ChangeScale(wheel.ButtonIndex == MouseButton.WheelUp ? 1 : -1, wheel.Position);
		if (@event is not InputEventMouseMotion motion) return;
		_mouseInside = true;
		var settings = SettingsManager.Instance;
		var draggers = settings.KeepsRightButton ? MouseButtonMask.Middle : MouseButtonMask.Right | MouseButtonMask.Middle;
		if ((motion.ButtonMask & draggers) != 0) MoveTo(_exact + (settings.DragsBackwards ? motion.Relative : -motion.Relative) / Zoom);
	}

	/// <summary>Centers the view on the point, or as close to it as the bounds allow.</summary>
	public void MoveTo(Vector2 center)
	{
		var half = Half;
		_exact   = new Vector2(Clamp(center.X, Bounds.Position.X, Bounds.End.X, half.X),
			Clamp(center.Y, Bounds.Position.Y, Bounds.End.Y, half.Y));
		Position = _exact.Round();
		Moved?.Invoke();
	}

	// A map smaller than the window sits in the middle of it.
	private static float Clamp(float center, float start, float end, float half) =>
		end - start <= half * 2 ? (start + end) / 2 : Mathf.Clamp(center, start + half, end - half);

	private Vector2 EdgeDirection()
	{
		if (SettingsManager.Instance.StaysAtEdge || !_mouseInside || Input.GetMouseButtonMask() != 0) return Vector2.Zero;

		var mouse = GetViewport().GetMousePosition();
		var size  = GetViewportRect().Size;
		return new Vector2(Side(mouse.X, size.X), Side(mouse.Y, size.Y));
	}

	private static int Side(float at, float size) => at < EdgeMargin ? -1 : at >= size - EdgeMargin ? 1 : 0;
}
