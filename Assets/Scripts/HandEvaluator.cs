using System.Collections.Generic;

namespace HoldEm
{
    public enum HandRank
    {
        HighCard, Pair, TwoPair, Trips, Straight, Flush, FullHouse, Quads, StraightFlush
    }

    /// <summary>
    /// Scores the best five-card hand among five to seven cards. A higher score wins,
    /// and equal scores split the pot.
    /// </summary>
    public static class HandEvaluator
    {
        public static HandRank RankOf(int score) => (HandRank)(score >> 20);

        public static int Evaluate(IReadOnlyList<Card> cards)
        {
            var counts = new int[15];
            var suits = new int[4];

            for (int i = 0; i < cards.Count; i++)
            {
                counts[cards[i].Rank]++;
                suits[(int)cards[i].Suit]++;
            }

            int flushSuit = -1;
            for (int s = 0; s < 4; s++)
                if (suits[s] >= 5)
                    flushSuit = s;

            var flushRanks = new bool[15];
            if (flushSuit >= 0)
            {
                for (int i = 0; i < cards.Count; i++)
                    if ((int)cards[i].Suit == flushSuit)
                        flushRanks[cards[i].Rank] = true;

                int high = StraightHigh(flushRanks);
                if (high > 0)
                    return Score(HandRank.StraightFlush, high);
            }

            int quad = 0, trip = 0, secondTrip = 0, pair = 0, secondPair = 0;
            for (int rank = 14; rank >= 2; rank--)
            {
                if (counts[rank] == 4)
                {
                    quad = rank;
                }
                else if (counts[rank] == 3)
                {
                    if (trip == 0) trip = rank;
                    else if (secondTrip == 0) secondTrip = rank;
                }
                else if (counts[rank] == 2)
                {
                    if (pair == 0) pair = rank;
                    else if (secondPair == 0) secondPair = rank;
                }
            }

            if (quad > 0)
                return WithKickers(HandRank.Quads, counts, 1, quad);

            // With seven cards a second set of trips can supply the pair.
            if (trip > 0 && (secondTrip > 0 || pair > 0))
                return Score(HandRank.FullHouse, trip, System.Math.Max(secondTrip, pair));

            if (flushSuit >= 0)
            {
                int score = (int)HandRank.Flush << 20;
                int shift = 16;
                for (int rank = 14; rank >= 2 && shift >= 0; rank--)
                {
                    if (!flushRanks[rank])
                        continue;
                    score |= rank << shift;
                    shift -= 4;
                }
                return score;
            }

            var present = new bool[15];
            for (int rank = 2; rank <= 14; rank++)
                present[rank] = counts[rank] > 0;

            int straight = StraightHigh(present);
            if (straight > 0)
                return Score(HandRank.Straight, straight);

            if (trip > 0)
                return WithKickers(HandRank.Trips, counts, 2, trip);
            if (secondPair > 0)
                return WithKickers(HandRank.TwoPair, counts, 1, pair, secondPair);
            if (pair > 0)
                return WithKickers(HandRank.Pair, counts, 3, pair);

            return WithKickers(HandRank.HighCard, counts, 5);
        }

        public static string Describe(int score)
        {
            switch (RankOf(score))
            {
                case HandRank.StraightFlush: return ((score >> 16) & 15) == 14 ? "a royal flush" : "a straight flush";
                case HandRank.Quads: return "four of a kind";
                case HandRank.FullHouse: return "a full house";
                case HandRank.Flush: return "a flush";
                case HandRank.Straight: return "a straight";
                case HandRank.Trips: return "three of a kind";
                case HandRank.TwoPair: return "two pair";
                case HandRank.Pair: return "a pair";
                default: return "high card";
            }
        }

        private static int StraightHigh(bool[] present)
        {
            int run = 0;
            for (int rank = 14; rank >= 1; rank--)
            {
                // The ace also plays low, below the two.
                bool has = rank == 1 ? present[14] : present[rank];
                run = has ? run + 1 : 0;
                if (run == 5)
                    return rank + 4;
            }
            return 0;
        }

        private static int Score(HandRank hand, int first, int second = 0) =>
            ((int)hand << 20) | (first << 16) | (second << 12);

        /// <summary>The made ranks first, then the highest other cards.</summary>
        private static int WithKickers(HandRank hand, int[] counts, int kickers, int first = 0, int second = 0)
        {
            int score = (int)hand << 20;
            int shift = 16;

            if (first > 0) { score |= first << shift; shift -= 4; }
            if (second > 0) { score |= second << shift; shift -= 4; }

            for (int rank = 14; rank >= 2 && kickers > 0; rank--)
            {
                if (counts[rank] == 0 || rank == first || rank == second)
                    continue;
                score |= rank << shift;
                shift -= 4;
                kickers--;
            }

            return score;
        }
    }
}
