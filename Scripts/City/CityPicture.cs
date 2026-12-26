using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>A picture of the whole map at its original size, put together from pieces that fit in the video card.</summary>
public static class CityPicture
{
	private const int Piece = 2048;

	/// <summary>Returns the file that it wrote, or null if it could not. The city should not move meanwhile.</summary>
	public static async Task<string> Take(Node2D city, Rect2 bounds)
	{
		if (DisplayServer.GetName() == "headless") return null; // nothing is drawn
		var corner  = (Vector2I)bounds.Position.Floor();
		var size    = (Vector2I)bounds.End.Ceil() - corner;
		var picture = Image.CreateEmpty(size.X, size.Y, false, Image.Format.Rgb8);
		var view    = new SubViewport { Size = new Vector2I(Piece, Piece), World2D = city.GetWorld2D(), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false };
		var camera  = new Camera2D { AnchorMode = Camera2D.AnchorModeEnum.FixedTopLeft };
		view.AddChild(camera);
		city.AddChild(view);
		try
		{
			for (int y = 0; y < size.Y; y += Piece)
				for (int x = 0; x < size.X; x += Piece)
				{
					camera.Position = corner + new Vector2I(x, y);
					camera.ForceUpdateScroll();
					// The first frame may still have the piece before.
					for (int i = 0; i < 2; i++) await city.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
					var piece = view.GetTexture().GetImage();
					piece.Convert(Image.Format.Rgb8);
					picture.BlitRect(piece, new Rect2I(0, 0, Piece, Piece), new Vector2I(x, y));
				}
		}
		finally
		{
			view.QueueFree();
		}
		return await Save(picture, "city");
	}

	/// <summary>Writes it behind the scenes. Returns the file, or null if it could not.</summary>
	public static Task<string> Save(Image picture, string name)
	{
		string folder = Path.Combine(OS.GetUserDataDir(), "pictures"), path = Path.Combine(folder, $"{name} {DateTime.Now:yyyy-MM-dd HH-mm-ss}.png");
		return Errands.Run(() =>
		{
			try
			{
				Directory.CreateDirectory(folder);
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				return null;
			}
			return picture.SavePng(path) == Error.Ok ? path : null;
		});
	}
}
