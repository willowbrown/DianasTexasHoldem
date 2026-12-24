using System;
using System.Collections.Generic;
using System.Linq;

namespace HoldEm
{
    /// <summary>
    /// A computer opponent. It sees only its own cards and the board, estimates its
    /// chance of winning by dealing out the rest many times, then bets by temperament.
    /// </summary>
    public sealed class Bot
    {
        private const int Trials = 300;

        private readonly Random random;

        /// <summary>Higher folds more. 0 to 1.</summary>
        public double Caution { get; }
        /// <summary>Higher bets and raises more. 0 to 1.</summary>
        public double Aggression { get; }
        /// <summary>How often it bets with nothing. 0 to 1.</summary>
        public double Bluff { get; }

        /// <summary>How far out its reading of its own cards can be. 0 plays them as they are.</summary>
        public double Misjudge { get; }

        public Bot(double caution, double aggression, double bluff, Random random = null, double misjudge = 0)
        {
            Misjudge = misjudge;
            Caution = caution;
            Aggression = aggression;
            Bluff = bluff;
            this.random = random ?? new Random();
        }

        public (ActionType action, int raiseTo) Decide(PokerGame game)
        {
            Player me = game.Players[game.Turn];
            int opponents = game.Players.Count(p => p != me && p.Live);
            double chance = WinChance(me.Hole, game.Board, opponents);
            chance = Math.Min(1, Math.Max(0, chance + (random.NextDouble() * 2 - 1) * Misjudge));

            // 1.0 is an average hand for this many players, so 1.5 is well above it.
            double strength = chance * (opponents + 1);
            int toCall = game.ToCall(me);
            double potOdds = toCall / (double)(game.Pot + toCall + 0.0001);
            double pressure = toCall / (double)(me.Chips + 0.0001);

            bool strong = strength > 1.9 - 0.5 * Aggression && chance > 0.25 + 0.4 * pressure;
            bool bluffing = toCall <= PokerGame.BigBlind * 2 && random.NextDouble() < Bluff;

            if (game.CanRaise(me) && ((strong && random.NextDouble() < 0.35 + 0.6 * Aggression) || bluffing))
            {
                int size = (int)(game.Pot * (0.5 + 0.5 * random.NextDouble()));
                int raiseTo = Math.Max(game.MinRaiseTo(me), game.CurrentBet + size);

                // Only a very good hand is worth a huge raise.
                if (chance < 0.7)
                    raiseTo = Math.Min(raiseTo, Math.Max(game.MinRaiseTo(me), me.Bet + me.Chips / 3));

                return (ActionType.Raise, Math.Min(raiseTo, game.MaxRaiseTo(me)));
            }

            if (toCall == 0)
                return (ActionType.CheckOrCall, 0);

            // Big bets usually mean good cards, so ask for more before calling them.
            bool worthIt = chance >= potOdds + 0.35 * pressure + 0.12 * (Caution - 0.5)
                           && strength > 0.5 + 0.7 * Caution;
            bool cheap = toCall <= PokerGame.BigBlind && strength > 0.4 + 0.8 * Caution;

            return worthIt || cheap ? (ActionType.CheckOrCall, 0) : (ActionType.Fold, 0);
        }

        /// <summary>Share of the pot these cards win on average against random hands.</summary>
        public double WinChance(IReadOnlyList<Card> hole, IReadOnlyList<Card> board, int opponents)
        {
            List<Card> unseen = Card.FullDeck()
                .Where(c => !hole.Any(h => Same(h, c)) && !board.Any(b => Same(b, c)))
                .ToList();

            double won = 0;
            var mine = new List<Card>(7);
            var theirs = new List<Card>(7);
            var table = new List<Card>(5);

            for (int trial = 0; trial < Trials; trial++)
            {
                int next = 0;
                Card Deal()
                {
                    int pick = random.Next(next, unseen.Count);
                    (unseen[next], unseen[pick]) = (unseen[pick], unseen[next]);
                    return unseen[next++];
                }

                table.Clear();
                table.AddRange(board);
                while (table.Count < 5)
                    table.Add(Deal());

                mine.Clear();
                mine.AddRange(hole);
                mine.AddRange(table);
                int myScore = HandEvaluator.Evaluate(mine);

                int ties = 0;
                bool lost = false;
                for (int o = 0; o < opponents && !lost; o++)
                {
                    theirs.Clear();
                    theirs.Add(Deal());
                    theirs.Add(Deal());
                    theirs.AddRange(table);

                    int score = HandEvaluator.Evaluate(theirs);
                    if (score > myScore) lost = true;
                    else if (score == myScore) ties++;
                }

                if (!lost)
                    won += 1.0 / (ties + 1);
            }

            return won / Trials;
        }

        private static bool Same(Card a, Card b) => a.Rank == b.Rank && a.Suit == b.Suit;
    }
}
