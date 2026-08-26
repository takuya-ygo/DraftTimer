using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DraftTimer
{
    public static class TimerSettingsEditorShared
    {
        public static IReadOnlyList<int> CardCountOptions { get; } = Enumerable.Range(1, 50).ToArray();
        public static IReadOnlyList<int> PackCountOptions { get; } = Enumerable.Range(1, 10).ToArray();
        public static IReadOnlyList<int> CardsPerPickOptions { get; } = Enumerable.Range(1, 5).ToArray();
        public static IReadOnlyList<int> DeckBuildMinuteOptions { get; } = Enumerable.Range(0, 61).ToArray();

        public static int GetSelectedInt(ComboBox comboBox, int fallback)
        {
            if (comboBox.SelectedItem is int number)
                return number;

            if (comboBox.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out int itemNumber))
            {
                return itemNumber;
            }

            return fallback;
        }

        public static void SelectInt(ComboBox comboBox, int value, int min, int max)
        {
            int selectedValue = Math.Clamp(value, min, max);
            comboBox.SelectedItem = selectedValue;

            // 従来の ComboBoxItem を使用する画面からでも利用できるようにする。
            if (comboBox.SelectedIndex >= 0) return;

            foreach (var item in comboBox.Items)
            {
                if (item is ComboBoxItem comboBoxItem &&
                    comboBoxItem.Content?.ToString() == selectedValue.ToString())
                {
                    comboBox.SelectedItem = comboBoxItem;
                    return;
                }
            }
        }

        public static void NormalizeNonNegative(TextBox textBox, ref int cachedValue)
        {
            if (int.TryParse(textBox.Text, out int value) && value >= 0)
            {
                cachedValue = value;
                return;
            }

            textBox.Text = cachedValue.ToString();
        }

        public static void NormalizePositive(TextBox textBox, ref int cachedValue)
        {
            if (int.TryParse(textBox.Text, out int value) && value > 0)
            {
                cachedValue = value;
                return;
            }

            textBox.Text = cachedValue.ToString();
        }

        public static string BuildStepPreview(
            int baseSeconds,
            int stepDecrease,
            int cardCount,
            int cardsPerPick,
            int maxPreviewCount = 3)
        {
            int turns = PickLabelHelper.TurnCount(cardCount, cardsPerPick);
            int previewCount = Math.Min(maxPreviewCount, turns);
            var text = new StringBuilder();

            text.AppendLine("1ピックの時間（秒）＝減少量×（パックの残枚数－１）＋下駄秒数");

            for (int turn = 1; turn <= previewCount; turn++)
            {
                int remainingCards = PickLabelHelper.RemainingCardsAtTurn(cardCount, cardsPerPick, turn);
                int seconds = PickLabelHelper.StepSeconds(baseSeconds, stepDecrease, remainingCards);
                string label = PickLabelHelper.BuildTurnLabel(turn, cardCount, cardsPerPick).Replace("：", "");

                text.Append($"{label}{seconds}秒");
                if (turn < previewCount) text.AppendLine();
            }

            if (turns > previewCount) text.AppendLine().Append("…");
            return text.ToString();
        }

        public static string BuildDirectionPreview(
            int packCount,
            PassDirectionMode directionMode,
            PassDirection initialDirection,
            int maxPreviewCount = 3)
        {
            int previewCount = Math.Min(maxPreviewCount, Math.Max(1, packCount));
            var text = new StringBuilder();

            for (int pack = 1; pack <= previewCount; pack++)
            {
                bool reverse = directionMode == PassDirectionMode.Alternate && pack % 2 == 0;
                PassDirection direction = reverse
                    ? (initialDirection == PassDirection.Left ? PassDirection.Right : PassDirection.Left)
                    : initialDirection;

                text.Append($"{pack}パック目：{(direction == PassDirection.Left ? "左" : "右")}");
                if (pack < previewCount) text.AppendLine();
            }

            if (packCount > previewCount) text.AppendLine().Append("…");
            return text.ToString();
        }

        public static string FormatEstimatedTime(TimerSettings settings)
        {
            int totalMinutes = TimerDurationEstimator.EstimateTotalMinutes(settings);
            return $"約{totalMinutes}分";
        }

        public static void CaptureSecondsInputRows(StackPanel container, List<int> values)
        {
            for (int index = 0; index < container.Children.Count; index++)
            {
                if (container.Children[index] is not StackPanel row ||
                    row.Children.Count < 2 ||
                    row.Children[1] is not TextBox input)
                {
                    continue;
                }

                while (values.Count <= index) values.Add(0);

                int cachedValue = values[index];
                NormalizePositive(input, ref cachedValue);
                values[index] = cachedValue;
            }
        }

        public static StackPanel CreateSecondsInputRow(
            string label,
            int seconds,
            bool isLastTurn,
            Action<int> onValueChanged,
            Action onValidated,
            double labelWidth = 150)
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 2, 0, 2)
            };

            row.Children.Add(new TextBlock
            {
                Text = label,
                Width = labelWidth,
                VerticalAlignment = VerticalAlignment.Center
            });

            if (isLastTurn)
            {
                row.Children.Add(new TextBlock
                {
                    Text = "N/A",
                    Width = 50,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = Brushes.Gray
                });
                return row;
            }

            int cachedValue = seconds;
            var input = new TextBox
            {
                Width = 50,
                Text = seconds.ToString()
            };

            input.LostFocus += (_, _) =>
            {
                NormalizePositive(input, ref cachedValue);
                onValueChanged(cachedValue);
                onValidated();
            };

            row.Children.Add(input);
            row.Children.Add(new TextBlock
            {
                Text = "秒",
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });

            return row;
        }
    }
}
