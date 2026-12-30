using System;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.State
{
    /// <summary>What the player may answer to a gift.</summary>
    [Flags]
    public enum GiftAnswer { None = 0, Refuse = 1, Postpone = 2, Accept = 4 }

    /// <summary>
    /// News of an event: the names of its title, text and reason in the file of phrases, with what each one mentions. The
    /// gifts also have what may be answered.
    /// </summary>
    public sealed record EventNews(string Title, string Text, string Reason, EventFacts Facts, EventFacts ReasonFacts, int Event, GiftAnswer Answers,
        int Invasion = 0, (int X, int Y)? Place = null)
    {
        /// <summary>An army is here, and not only on its way.</summary>
        public bool TellsAttack => Title.Contains("_attacks_you", StringComparison.Ordinal) && Text.EndsWith("_alert", StringComparison.Ordinal);
    }
}
