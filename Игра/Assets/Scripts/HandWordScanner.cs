using System.Collections.Generic;
using System.Linq;

namespace Zastava
{
    internal static class HandWordScanner
    {
        public static IReadOnlyList<HandWordMatch> Scan(IReadOnlyList<Tile> hand, WordCatalog catalog)
        {
            var matches = new List<HandWordMatch>();
            if (hand == null || catalog == null || hand.Count < WordCatalog.MinimumWordLength)
                return matches;

            var letters = new char[hand.Count];
            for (int start = 0; start <= hand.Count - WordCatalog.MinimumWordLength; start++)
            {
                int available = hand.Count - start;
                for (int offset = 0; offset < available; offset++)
                    letters[offset] = hand[start + offset].Letter;
                for (int length = WordCatalog.MinimumWordLength; length <= available; length++)
                {
                    var word = catalog.Find(new string(letters, 0, length));
                    if (word == null)
                        continue;
                    matches.Add(new HandWordMatch(word, start, hand.Skip(start).Take(length).ToArray()));
                }
            }
            return matches;
        }
    }
}
