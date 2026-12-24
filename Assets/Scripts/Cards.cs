using System;
using System.Collections.Generic;

namespace HoldEm
{
    public enum Suit { Clubs, Diamonds, Hearts, Spades }

    public readonly struct Card
    {
        /// <summary>2 to 14, where 11 is a jack and 14 an ace.</summary>
        public int Rank { get; }
        public Suit Suit { get; }

        public Card(int rank, Suit suit)
        {
            Rank = rank;
            Suit = suit;
        }

        public string RankText => Rank switch
        {
            11 => "J",
            12 => "Q",
            13 => "K",
            14 => "A",
            _ => Rank.ToString()
        };

        public string SuitText => Suit switch
        {
            Suit.Clubs => "\u2663",
            Suit.Diamonds => "\u2666",
            Suit.Hearts => "\u2665",
            _ => "\u2660"
        };

        public bool IsRed => Suit == Suit.Diamonds || Suit == Suit.Hearts;

        public override string ToString() => RankText + SuitText;

        public static List<Card> FullDeck()
        {
            var deck = new List<Card>(52);
            foreach (Suit suit in (Suit[])Enum.GetValues(typeof(Suit)))
                for (int rank = 2; rank <= 14; rank++)
                    deck.Add(new Card(rank, suit));
            return deck;
        }

        public static void Shuffle(List<Card> cards, Random random)
        {
            for (int i = cards.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }
        }
    }
}
