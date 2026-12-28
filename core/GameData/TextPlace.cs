namespace Pharaoh.Core.GameData
{
    /// <summary>The place of each text of the original, which is its name in the translations.</summary>
    public static class TextPlace
    {
        private static readonly string[] Parts = ["title", "caption", "text"];

        public static string OfLine(int section, int line)    => $"text/{section}/{line}";
        public static string OfMessage(int number, int part) => $"message/{number}/{Parts[part]}";
        public static string OfEvent(string name)             => $"event/{name}";
        public static string OfMission(int number)            => $"mission/{number}";
    }
}
