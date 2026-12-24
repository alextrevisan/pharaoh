using Godot;

namespace pharaoh.Scripts.City;

/// <summary>
/// Moves the city view with the arrow keys, with the mouse at the window edge or by dragging with the right
/// or the middle one, without ever leaving <see cref="Bounds"/>.
/// </summary>
public partial class CityCamera : Camera2D
{
	private const float Speed      = 900; // pixels per second
	private const float EdgeMargin = 5;

	private Vector2 _exact; // the actual position is rounded, so the original pixels do not shimmer
	private bool _mouseInside;

	public Rect2 Bounds { get; set; }

	public override void _Ready() => GetViewport().SizeChanged += Reclamp;

	public override void _ExitTree() => GetViewport().SizeChanged -= Reclamp;

	public override void _Notification(int what)
	{
		if (what == NotificationWMMouseExit || what == NotificationApplicationFocusOut) _mouseInside = false;
	}

	public override void _Process(double delta)
	{
		var direction = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down") + EdgeDirection();
		if (direction != Vector2.Zero) MoveTo(_exact + direction.LimitLength() * Speed * (float)delta);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is not InputEventMouseMotion motion) return;
		_mouseInside = true;
		if ((motion.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0) MoveTo(_exact - motion.Relative);
	}

	/// <summary>Centers the view on the point, or as close to it as the bounds allow.</summary>
	public void MoveTo(Vector2 center)
	{
		var half = GetViewportRect().Size / 2;
		_exact   = new Vector2(Clamp(center.X, Bounds.Position.X, Bounds.End.X, half.X),
			Clamp(center.Y, Bounds.Position.Y, Bounds.End.Y, half.Y));
		Position = _exact.Round();
	}

	// A map smaller than the window sits in the middle of it.
	private static float Clamp(float center, float start, float end, float half) =>
		end - start <= half * 2 ? (start + end) / 2 : Mathf.Clamp(center, start + half, end - half);

	private Vector2 EdgeDirection()
	{
		if (!_mouseInside || Input.GetMouseButtonMask() != 0) return Vector2.Zero;

		var mouse = GetViewport().GetMousePosition();
		var size  = GetViewportRect().Size;
		return new Vector2(Side(mouse.X, size.X), Side(mouse.Y, size.Y));
	}

	private static int Side(float at, float size) => at < EdgeMargin ? -1 : at >= size - EdgeMargin ? 1 : 0;

	private void Reclamp() => MoveTo(_exact);
}
