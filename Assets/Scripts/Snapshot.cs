using System;
using System.Collections.Generic;
using System.Linq;

namespace HoldEm
{
    [Serializable]
    public sealed class SeatState
    {
        public string name, lastAction;
        public int chips, bet, committed;
        public bool folded, acted, inHand;
        /// <summary>One number per card, or -1 for a card this viewer may not see.</summary>
        public int[] cards;
    }

    [Serializable]
    public sealed class WinState
    {
        public int seat, amount, score, bonus;
    }

    /// <summary>The table as one player is allowed to see it, turned so that they are seat 0.</summary>
    [Serializable]
    public sealed class Snapshot
    {
        public SeatState[] seats;
        public int[] board;
        public string[] log;
        public WinState[] results;
        public int street, dealer, turn, currentBet, minRaise;
        public bool showdown;
    }

    public sealed partial class PokerGame
    {
        private const int LogLines = 14;

        /// <summary>The view from one seat. With ownCards false, that seat's cards stay hidden too.</summary>
        public Snapshot View(int viewer, bool ownCards)
        {
            int count = Players.Count;
            int Turned(int seat) => seat < 0 ? -1 : (seat - viewer + count) % count;
            bool reveal = ShowdownReached && Street == Street.HandOver;

            return new Snapshot
            {
                seats = Enumerable.Range(0, count).Select(i =>
                {
                    int seat = (viewer + i) % count;
                    Player p = Players[seat];
                    bool visible = (seat == viewer && ownCards) || (reveal && p.Live);
                    return new SeatState
                    {
                        name = p.Name, lastAction = p.LastAction, chips = p.Chips, bet = p.Bet,
                        committed = p.Committed, folded = p.Folded, acted = p.Acted, inHand = p.InHand,
                        cards = p.Hole.Select(c => visible ? Code(c) : -1).ToArray()
                    };
                }).ToArray(),
                board = Board.Select(Code).ToArray(),
                log = Log.Skip(Math.Max(0, Log.Count - LogLines)).ToArray(),
                results = Results.Select(r => new WinState
                {
                    seat = Turned(Players.IndexOf(r.Winner)), amount = r.Amount, score = r.Score, bonus = r.Bonus
                }).ToArray(),
                street = (int)Street,
                dealer = Turned(Dealer),
                turn = Turned(Turn),
                currentBet = CurrentBet,
                minRaise = minRaise,
                showdown = ShowdownReached
            };
        }

        /// <summary>Makes this table match a view sent by the host.</summary>
        public void Load(Snapshot view)
        {
            for (int i = 0; i < Players.Count && i < view.seats.Length; i++)
            {
                SeatState s = view.seats[i];
                Player p = Players[i];
                p.Name = s.name;
                p.LastAction = s.lastAction;
                p.Chips = s.chips;
                p.Bet = s.bet;
                p.Committed = s.committed;
                p.Folded = s.folded;
                p.Acted = s.acted;
                p.InHand = s.inHand;
                p.Hole.Clear();
                p.Hole.AddRange(s.cards.Select(FromCode));
            }

            Board.Clear();
            Board.AddRange(view.board.Select(FromCode));
            Log.Clear();
            Log.AddRange(view.log);
            Results.Clear();
            Results.AddRange(view.results.Select(w => new HandResult(Players[w.seat], w.amount, w.score, w.bonus)));
            Street = (Street)view.street;
            Dealer = view.dealer;
            Turn = view.turn;
            CurrentBet = view.currentBet;
            minRaise = view.minRaise;
            ShowdownReached = view.showdown;
        }

        private static int Code(Card card) => card.Rank * 4 + (int)card.Suit;

        // A hidden card is only ever drawn face down, so any card will stand in for it.
        private static Card FromCode(int code) =>
            code < 0 ? new Card(2, Suit.Clubs) : new Card(code / 4, (Suit)(code % 4));
    }
}
