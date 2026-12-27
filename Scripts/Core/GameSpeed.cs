namespace pharaoh.Scripts.Core;

/// <summary>Speed of time, from 10% to 100%, as in the original options.</summary>
public static class GameSpeed
{
	public const int Lowest = 10, Highest = 100, Interval = 10, Default = 70;
	/// <summary>The fastest while an army arrives, if the player wants it to slow down.</summary>
	public const int UnderAttack = 30;

	// Measured in the original: 100%, 90% and 80%.
	private static readonly double[] Steps = [502, 352, 242, 162, 112, 82, 57, 37, 22, 2.3];

	/// <summary>How long one step of the city clock lasts.</summary>
	public static double StepMilliseconds(int speed) => Steps[System.Math.Clamp(speed / Interval, 1, Steps.Length) - 1];
}
