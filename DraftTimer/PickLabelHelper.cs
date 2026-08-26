using System;

namespace DraftTimer
{
    public static class PickLabelHelper
    {
        public static int TurnCount(int cardCount, int cardsPerPick)
        {
            cardsPerPick = Math.Max(1, cardsPerPick);
            cardCount = Math.Max(0, cardCount);
            return (cardCount + cardsPerPick - 1) / cardsPerPick; // ceil
        }

        public static string BuildTurnLabel(int turnIndex1Based, int cardCount, int cardsPerPick)
        {
            cardsPerPick = Math.Max(1, cardsPerPick);
            cardCount = Math.Max(0, cardCount);

            int start = (turnIndex1Based - 1) * cardsPerPick + 1;
            int end = Math.Min(start + cardsPerPick - 1, cardCount);
            int remain = Math.Max(0, cardCount - (turnIndex1Based - 1) * cardsPerPick);

            string range = (start == end) ? $"{start}枚目" : $"{start}～{end}枚目";
            return $"{range}（{remain}枚残）：";
        }
        public static int RemainingCardsAtTurn(int cardCount, int cardsPerPick, int turn1Based)
        {
            int rem = cardCount - (turn1Based - 1) * cardsPerPick;
            return rem < 1 ? 1 : rem;
        }

        public static int StepSeconds(int baseSeconds, int stepDecrease, int remainingCards)
        {
            return baseSeconds + stepDecrease * (remainingCards - 1);
        }
    }
}
