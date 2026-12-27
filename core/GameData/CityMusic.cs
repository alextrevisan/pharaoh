using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// What plays in a city, as music.txt says: each mission has its own tunes, which go with the size of the city, and between
    /// them there may be a quiet piece and some seconds of silence.
    /// </summary>
    public class CityMusic
    {
        private const string Folder = "Audio/Music/", Battle = Folder + "Battle.mp3", QuietMark = "AMBIENT";
        private const char Comment = ';';

        private enum Turn { Tune, Quiet, Silence, Wait }

        private readonly record struct Tune(string File, int Delay, int Least, int Most, bool IsFollowed)
        {
            public bool Suits(int population) => population >= Least && population <= Most;
        }

        private readonly List<Tune> _tunes = [];
        private readonly List<string> _quiet = [];
        private readonly Func<int, int> _pick;
        private int _next, _delay;
        private string? _last;
        private double _since;
        private Turn _turn;
        private bool _hadBattle;

        /// <summary>The tunes that suit the city come in any order, instead of taking turns.</summary>
        public bool IsShuffled { get; set; }

        /// <summary>The missions without tunes of their own, and the maps out of the campaign, have those of the first one.</summary>
        public CityMusic(string text, int mission, Func<int, int>? pick = null)
        {
            _pick = pick ?? Random.Shared.Next;
            Read(text, mission);
            if (_tunes.Count == 0) Read(text, 0);
        }

        /// <summary>The next file, to be asked for whenever nothing is playing, or null if it is time for silence.</summary>
        public string? Next(double now, int population)
        {
            if (_tunes.Count == 0) return null;
            switch (_turn)
            {
                case Turn.Tune:
                    var tune = Choose(population);
                    _delay = tune.Delay;
                    _turn  = tune.IsFollowed ? Turn.Quiet : Turn.Silence;
                    return tune.File;
                case Turn.Quiet:
                    _turn = Turn.Silence;
                    return _quiet.Count > 0 ? _quiet[_pick(_quiet.Count)] : null;
                case Turn.Silence:
                    (_since, _turn) = (now, Turn.Wait);
                    return null;
                default:
                    if (now > _since + _delay) _turn = Turn.Tune;
                    return null;
            }
        }

        /// <summary>The music of the battle, once for each time that enemies come. It does not wait for what is playing.</summary>
        public string? Alarm(bool hasEnemies)
        {
            bool isNew = hasEnemies && !_hadBattle;
            _hadBattle = hasEnemies;
            return isNew ? Battle : null;
        }

        /// <summary>The tunes for a population are together in the file, and take turns.</summary>
        private Tune Choose(int population)
        {
            if (IsShuffled && _tunes.Where(each => each.Suits(population)).ToArray() is { Length: > 1 } suited)
            {
                var others = suited.Where(each => each.File != _last).ToArray(); // the same one does not come twice in a row
                var picked = others.Length > 0 ? others[_pick(others.Length)] : suited[0];
                _last = picked.File;
                _next = _tunes.IndexOf(picked) + 1;
                return picked;
            }
            if (_next >= _tunes.Count || !_tunes[_next].Suits(population)) _next = Math.Max(0, _tunes.FindIndex(each => each.Suits(population)));
            var tune = _tunes[_next];
            _next++;
            _last = tune.File;
            return tune;
        }

        private void Read(string text, int mission)
        {
            bool isOurs = false;
            foreach (string line in text.Split('\n'))
            {
                string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || parts[0][0] == Comment) continue;
                if (parts[0] == QuietMark)
                {
                    if (isOurs && _tunes.Count > 0) _tunes[^1] = _tunes[^1] with { IsFollowed = true };
                    continue;
                }
                if (parts.Length < 6 || !parts.Skip(2).Take(4).All(part => int.TryParse(part, out _))) continue;
                int[] numbers = parts.Skip(2).Take(4).Select(int.Parse).ToArray();
                isOurs = numbers[0] == mission;
                if (!isOurs) continue;
                if (parts[1] == "M") _tunes.Add(new Tune(Folder + parts[0], numbers[1], numbers[2], numbers[3], false));
                else _quiet.Add(Folder + parts[0]);
            }
        }
    }
}
