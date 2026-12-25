using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace pharaoh.Scripts.Core;

/// <summary>Work done behind the scenes. The game does not close before it ends, as what it makes belongs to Godot.</summary>
public static class Errands
{
	private static readonly List<Task> Running = [];

	/// <summary>Starts it on another thread. Only from the main one.</summary>
	public static Task<T> Run<T>(Func<T> work)
	{
		Running.RemoveAll(task => task.IsCompleted);
		var started = Task.Run(work);
		Running.Add(started);
		return started;
	}

	/// <summary>Waits for all of them, however they end.</summary>
	public static void Finish()
	{
		Task.WhenAll(Running.Select(task => task.ContinueWith(_ => { }, TaskScheduler.Default))).Wait();
		Running.Clear();
	}
}
