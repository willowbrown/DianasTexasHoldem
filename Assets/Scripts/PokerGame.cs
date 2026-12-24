using System;
using System.Collections.Generic;
using System.Linq;

namespace HoldEm
{
    public enum Street { PreFlop, Flop, Turn, River, HandOver }

    public enum ActionType { Fold, CheckOrCall, Raise }

    public sealed class Player
    {
        public string Name;
        public int Chips;
        public readonly List<Card> Hole = new List<Card>(2);

        /// <summary>Chips put in during this betting round.</summary>
        public int Bet;
        /// <summary>Chips put in during the whole hand.</summary>
        public int Committed;

        public bool Folded;
        public bool Acted;
        public bool InHand;
        public string LastAction = "";

        public bool CanAct => InHand && !Folded && Chips > 0;
        public bool Live => InHand && !Folded;
        public bool AllIn => Live && Chips == 0;
    }

    /// <summary>A share of a pot. Score is -1 when everyone else folded.</summary>
    public sealed class HandResult
    {
        public Player Winner { get; }
        public int Amount { get; }
        public int Score { get; }
        public int Bonus { get; }

        public HandResult(Player winner, int amount, int score, int bonus)
        {
            Winner = winner;
            Amount = amount;
            Score = score;
            Bonus = bonus;
        }
    }

    /// <summary>No-limit Texas hold'em. No Unity types, so it can be tested on its own.</summary>
    public sealed partial class PokerGame
    {
        public const int SmallBlind = 10;
        public const int BigBlind = 20;

        private readonly Random random;
        private List<Card> deck = new List<Card>();
        private int minRaise;

        public List<Player> Players { get; } = new List<Player>();
        public List<Card> Board { get; } = new List<Card>();
        public List<string> Log { get; } = new List<string>();

        /// <summary>Who won the last hand.</summary>
        public List<HandResult> Results { get; } = new List<HandResult>();
        /// <summary>Chips the house has added as bonuses.</summary>
        public int BonusChipsPaid { get; private set; }

        public Street Street { get; private set; } = Street.HandOver;
        public int Dealer { get; private set; } = -1;
        /// <summary>Seat to act, or -1 when nobody is.</summary>
        public int Turn { get; private set; } = -1;
        public int CurrentBet { get; private set; }
        public bool ShowdownReached { get; private set; }

        public int Pot => Players.Sum(p => p.Committed);

        public PokerGame(IEnumerable<string> names, int startingChips, Random random = null)
        {
            this.random = random ?? new Random();
            foreach (string name in names)
                Players.Add(new Player { Name = name, Chips = startingChips });

            if (Players.Count < 2 || Players.Count > 10)
                throw new ArgumentException("Hold'em needs two to ten players.");
        }

        public bool CanStartHand => Street == Street.HandOver && Players.Count(p => p.Chips > 0) > 1;

        public void StartHand()
        {
            if (!CanStartHand)
                throw new InvalidOperationException("A hand cannot start now.");

            Board.Clear();
            Log.Clear();
            Results.Clear();
            ShowdownReached = false;
            deck = Card.FullDeck();
            Card.Shuffle(deck, random);

            foreach (Player p in Players)
            {
                p.Hole.Clear();
                p.Bet = p.Committed = 0;
                p.Folded = p.Acted = false;
                p.InHand = p.Chips > 0;
                p.LastAction = p.InHand ? "" : "Out";
            }

            Dealer = NextSeat(Dealer, p => p.InHand);

            // Heads-up, the dealer posts the small blind and acts first before the flop.
            bool headsUp = Players.Count(p => p.InHand) == 2;
            int small = headsUp ? Dealer : NextSeat(Dealer, p => p.InHand);
            int big = NextSeat(small, p => p.InHand);

            for (int round = 0; round < 2; round++)
            {
                int seat = Dealer;
                for (int i = Players.Count(p => p.InHand); i > 0; i--)
                {
                    seat = NextSeat(seat, p => p.InHand);
                    Players[seat].Hole.Add(Draw());
                }
            }

            Street = Street.PreFlop;
            PostBlind(small, SmallBlind, "Small blind");
            PostBlind(big, BigBlind, "Big blind");
            CurrentBet = BigBlind;
            minRaise = BigBlind;
            MoveOn(big);
        }

        public int ToCall(Player p) => Math.Max(0, Math.Min(CurrentBet - p.Bet, p.Chips));

        /// <summary>The largest total bet this player can make this round (all in).</summary>
        public int MaxRaiseTo(Player p) => p.Bet + p.Chips;

        public int MinRaiseTo(Player p) => Math.Min(CurrentBet + minRaise, MaxRaiseTo(p));

        public bool CanRaise(Player p) =>
            !p.Acted && p.CanAct && MaxRaiseTo(p) > CurrentBet &&
            Players.Any(other => other != p && other.CanAct);

        public void Act(ActionType action, int raiseTo = 0)
        {
            if (Turn < 0)
                throw new InvalidOperationException("Nobody is due to act.");

            Player p = Players[Turn];

            if (action == ActionType.Raise && !CanRaise(p))
                action = ActionType.CheckOrCall;

            switch (action)
            {
                case ActionType.Fold:
                    p.Folded = true;
                    p.LastAction = "Fold";
                    break;

                case ActionType.CheckOrCall:
                    int call = ToCall(p);
                    Put(p, call);
                    p.LastAction = call == 0 ? "Check" : p.Chips == 0 ? "All in" : "Call " + call;
                    break;

                case ActionType.Raise:
                    int target = Math.Max(MinRaiseTo(p), Math.Min(raiseTo, MaxRaiseTo(p)));
                    int increase = target - CurrentBet;
                    Put(p, target - p.Bet);

                    // A short all-in does not let players who have acted raise again.
                    if (increase >= minRaise)
                    {
                        minRaise = increase;
                        foreach (Player other in Players)
                            other.Acted = false;
                    }

                    CurrentBet = target;
                    p.LastAction = p.Chips == 0 ? "All in " + target : "Raise to " + target;
                    break;
            }

            p.Acted = true;
            Log.Add($"{p.Name}: {p.LastAction}");
            MoveOn(Turn);
        }

        private void MoveOn(int from)
        {
            if (Players.Count(p => p.Live) == 1)
            {
                Player winner = Players.First(p => p.Live);
                int pot = Pot;
                winner.Chips += pot;
                Log.Add($"{winner.Name} won {pot}.");
                Results.Add(new HandResult(winner, pot, -1, 0));
                Finish();
                return;
            }

            int next = NextSeat(from, NeedsToAct);
            if (next >= 0)
            {
                Turn = next;
                return;
            }

            EndStreet();
        }

        private bool NeedsToAct(Player p) =>
            p.CanAct && (p.Bet < CurrentBet || (!p.Acted && Players.Count(o => o.CanAct) > 1));

        private void EndStreet()
        {
            if (Street == Street.River)
            {
                Showdown();
                return;
            }

            foreach (Player p in Players)
            {
                p.Bet = 0;
                p.Acted = false;
                if (p.Live && p.Chips > 0)
                    p.LastAction = "";
            }

            CurrentBet = 0;
            minRaise = BigBlind;
            Street++;

            for (int i = Street == Street.Flop ? 3 : 1; i > 0; i--)
                Board.Add(Draw());

            Log.Add($"{Street}: {string.Join(" ", Board)}");

            // When nobody can bet any more, this runs on to the showdown.
            MoveOn(Dealer);
        }

        private void Showdown()
        {
            ShowdownReached = true;

            var scores = new Dictionary<Player, int>();
            foreach (Player p in Players.Where(p => p.Live))
            {
                scores[p] = HandEvaluator.Evaluate(p.Hole.Concat(Board).ToList());
                p.LastAction = HandEvaluator.Describe(scores[p]);
            }

            var won = new Dictionary<Player, int>();
            int previous = 0;
            int carried = 0;

            // One pot for each level of all-in, contested only by those who paid into it.
            foreach (int level in Players.Where(p => p.Committed > 0).Select(p => p.Committed).Distinct().OrderBy(c => c).ToList())
            {
                int amount = carried + Players.Sum(p => Math.Max(0, Math.Min(p.Committed, level) - previous));
                previous = level;

                List<Player> eligible = scores.Keys.Where(p => p.Committed >= level).ToList();
                if (eligible.Count == 0)
                {
                    carried = amount;
                    continue;
                }
                carried = 0;

                int best = eligible.Max(p => scores[p]);
                List<Player> winners = eligible.Where(p => scores[p] == best)
                    .OrderBy(p => (Players.IndexOf(p) - Dealer - 1 + Players.Count) % Players.Count)
                    .ToList();

                for (int i = 0; i < winners.Count; i++)
                {
                    // Odd chips go to the first winners left of the dealer.
                    int share = amount / winners.Count + (i < amount % winners.Count ? 1 : 0);
                    won.TryGetValue(winners[i], out int soFar);
                    won[winners[i]] = soFar + share;
                }
            }

            // Chips folded in above every remaining player's stake go to the best hand.
            if (carried > 0)
            {
                Player top = scores.Keys.OrderByDescending(p => scores[p]).First();
                won.TryGetValue(top, out int soFar);
                won[top] = soFar + carried;
            }

            int topScore = scores.Values.Max();

            foreach (KeyValuePair<Player, int> share in won)
            {
                Player p = share.Key;
                int score = scores[p];
                p.Chips += share.Value;

                // An all-in opponent can leave chips unmatched, which simply come back.
                if (score < topScore && share.Value <= p.Committed)
                {
                    Log.Add($"{p.Name} got back {share.Value}.");
                    continue;
                }

                Log.Add($"{p.Name} won {share.Value} with {HandEvaluator.Describe(score)}.");

                int bonus = score == topScore ? BonusFor(score) : 0;
                if (bonus > 0)
                {
                    p.Chips += bonus;
                    BonusChipsPaid += bonus;
                    Log.Add($"{p.Name}: {bonus} bonus for {HandEvaluator.Describe(score)}.");
                }

                Results.Add(new HandResult(p, share.Value, score, bonus));
            }

            Finish();
        }

        /// <summary>The house pays extra for winning a showdown with a big hand.</summary>
        public static int BonusFor(int score)
        {
            switch (HandEvaluator.RankOf(score))
            {
                case HandRank.Flush: return 50;
                case HandRank.FullHouse: return 100;
                case HandRank.Quads: return 250;
                case HandRank.StraightFlush: return ((score >> 16) & 15) == 14 ? 1000 : 500;
                default: return 0;
            }
        }

        private void Finish()
        {
            foreach (Player p in Players)
                p.Bet = p.Committed = 0;

            Street = Street.HandOver;
            Turn = -1;
            CurrentBet = 0;
        }

        private void PostBlind(int seat, int amount, string label)
        {
            Player p = Players[seat];
            Put(p, Math.Min(amount, p.Chips));
            p.LastAction = label;
        }

        private static void Put(Player p, int amount)
        {
            p.Chips -= amount;
            p.Bet += amount;
            p.Committed += amount;
        }

        private Card Draw()
        {
            Card card = deck[deck.Count - 1];
            deck.RemoveAt(deck.Count - 1);
            return card;
        }

        /// <summary>The next seat clockwise that matches, or -1.</summary>
        private int NextSeat(int from, Func<Player, bool> match)
        {
            for (int i = 1; i <= Players.Count; i++)
            {
                int seat = (from + i) % Players.Count;
                if (match(Players[seat]))
                    return seat;
            }
            return -1;
        }
    }
}
