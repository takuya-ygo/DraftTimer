using Xunit;
using DraftTimer;

namespace DraftTimer.Tests
{
    public class PickLabelHelperTests
    {
        [Theory]
        [InlineData(15, 1, 15)]
        [InlineData(15, 2, 8)]
        [InlineData(15, 3, 5)]
        [InlineData(15, 4, 4)]
        [InlineData(15, 5, 3)]
        [InlineData(15, 15, 1)]
        [InlineData(15, 20, 1)]
        [InlineData(0, 1, 0)]
        [InlineData(1, 1, 1)]
        [InlineData(1, 2, 1)]
        [InlineData(14, 3, 5)]
        [InlineData(16, 3, 6)]
        public void TurnCount_ShouldCalculateCorrectly(int cardCount, int cardsPerPick, int expected)
        {
            int result = PickLabelHelper.TurnCount(cardCount, cardsPerPick);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(0, 1, 0)]
        [InlineData(1, 0, 1)]
        [InlineData(-1, 1, 0)]
        [InlineData(15, -1, 15)]
        public void TurnCount_ShouldHandleEdgeCases(int cardCount, int cardsPerPick, int expected)
        {
            int result = PickLabelHelper.TurnCount(cardCount, cardsPerPick);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(1, 15, 1, "1枚目（15枚残）：")]
        [InlineData(1, 15, 2, "1～2枚目（15枚残）：")]
        [InlineData(2, 15, 2, "3～4枚目（13枚残）：")]
        [InlineData(8, 15, 2, "15枚目（1枚残）：")]
        [InlineData(1, 15, 3, "1～3枚目（15枚残）：")]
        [InlineData(5, 15, 3, "13～15枚目（3枚残）：")]
        [InlineData(1, 1, 1, "1枚目（1枚残）：")]
        public void BuildTurnLabel_ShouldFormatCorrectly(int turnIndex, int cardCount, int cardsPerPick, string expected)
        {
            string result = PickLabelHelper.BuildTurnLabel(turnIndex, cardCount, cardsPerPick);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(1, 15, 1, 15)]
        [InlineData(1, 15, 2, 15)]
        [InlineData(2, 15, 2, 13)]
        [InlineData(8, 15, 2, 1)]
        [InlineData(1, 15, 3, 15)]
        [InlineData(5, 15, 3, 3)]
        [InlineData(1, 1, 1, 1)]
        public void RemainingCardsAtTurn_ShouldCalculateCorrectly(int turn1Based, int cardCount, int cardsPerPick, int expected)
        {
            int result = PickLabelHelper.RemainingCardsAtTurn(cardCount, cardsPerPick, turn1Based);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(1, 15, 1, 15)]
        [InlineData(8, 15, 2, 1)]
        [InlineData(6, 15, 2, 5)]
        public void RemainingCardsAtTurn_ShouldReturnAtLeastOne(int turn1Based, int cardCount, int cardsPerPick, int expected)
        {
            int result = PickLabelHelper.RemainingCardsAtTurn(cardCount, cardsPerPick, turn1Based);
            Assert.True(result >= 1);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(10, 3, 15, 52)]
        [InlineData(10, 3, 1, 10)]
        [InlineData(0, 3, 15, 42)]
        [InlineData(10, 0, 15, 10)]
        [InlineData(5, 2, 10, 23)]
        [InlineData(5, 2, 1, 5)]
        public void StepSeconds_ShouldCalculateCorrectly(int baseSeconds, int stepDecrease, int remainingCards, int expected)
        {
            int result = PickLabelHelper.StepSeconds(baseSeconds, stepDecrease, remainingCards);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(10, 3, 0, 7)]
        [InlineData(10, 3, -1, 4)]
        public void StepSeconds_ShouldHandleEdgeCases(int baseSeconds, int stepDecrease, int remainingCards, int expected)
        {
            int result = PickLabelHelper.StepSeconds(baseSeconds, stepDecrease, remainingCards);
            Assert.Equal(expected, result);
        }
    }
}
