using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RevitProjectDataAddin
{
    public partial class LevelBendForm : UserControl
    {
        private int levelCount;
        private int bendCount;
        public List<string> LevelValues { get; private set; }
        public List<string> BendValues { get; private set; }

        public List<string> XOffsets { get; private set; }
        public List<string> YOffsets { get; private set; }


        public LevelBendForm(int levels, int bends)
        {
            InitializeComponent();
            levelCount = levels;
            bendCount = bends;
            LevelValues = new List<string>();
            BendValues = new List<string>();
            XOffsets = new List<string>();
            YOffsets = new List<string>();
            GenerateDynamicContent();
        }

        public LevelBendForm(int levels, int bends, List<string> existingLevelValues, List<string> existingBendValues, List<string> existingX_Values, List<string> existingY_Values)
        {
            InitializeComponent();
            levelCount = levels;
            bendCount = bends;
            LevelValues = new List<string>();
            BendValues = new List<string>();
            XOffsets = new List<string>();
            YOffsets = new List<string>();
            GenerateDynamicContent();

            for (int i = 0; i < levelCount && i < existingLevelValues?.Count; i++)
            {
                TextBox levelTextBox = ContentGrid.Children.OfType<TextBox>().FirstOrDefault(tb => tb.Name == $"LevelTextBox{i}");
                if (levelTextBox != null)
                {
                    levelTextBox.Text = existingLevelValues[i];
                }
            }

            for (int i = 0; i < bendCount && i < existingBendValues?.Count; i++)
            {
                TextBox bendTextBox = ContentGrid.Children.OfType<TextBox>().FirstOrDefault(tb => tb.Name == $"BendTextBox{i}");
                if (bendTextBox != null)
                {
                    bendTextBox.Text = existingBendValues[i];
                }
            }

            // Gán giá trị cho XOffsets
            for (int i = 0; i < bendCount && i < existingX_Values?.Count; i++)
            {
                TextBox xOffsetTextBox = ContentGrid.Children.OfType<TextBox>().FirstOrDefault(tb => tb.Name == $"XOffsetTextBox{i}");
                if (xOffsetTextBox != null)
                {
                    xOffsetTextBox.Text = existingX_Values[i];
                }
            }

            // Gán giá trị cho YOffsets
            for (int i = 0; i < bendCount && i < existingY_Values?.Count; i++)
            {
                TextBox yOffsetTextBox = ContentGrid.Children.OfType<TextBox>().FirstOrDefault(tb => tb.Name == $"YOffsetTextBox{i}");
                if (yOffsetTextBox != null)
                {
                    yOffsetTextBox.Text = existingY_Values[i];
                }
            }

        }

        private void GenerateDynamicContent()
        {
            ContentGrid.RowDefinitions.Clear();
            ContentGrid.Children.Clear();

            int rowCount = Math.Max(levelCount, bendCount);
            for (int i = 0; i < rowCount; i++)
            {
                ContentGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 30 });

                if (i < levelCount)
                {
                    TextBlock levelLabel = new TextBlock
                    {
                        Text = $"段 {i + 1}",
                        Margin = new Thickness(5),
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    TextBox levelTextBox = new TextBox
                    {
                        Height = 25,
                        Margin = new Thickness(5),
                        Padding = new Thickness(3),
                        BorderBrush = Brushes.Gray,
                        BorderThickness = new Thickness(1),
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Name = $"LevelTextBox{i}",
                    };

                    Grid.SetRow(levelLabel, i);
                    Grid.SetColumn(levelLabel, 0);
                    Grid.SetRow(levelTextBox, i);
                    Grid.SetColumn(levelTextBox, 1);

                    ContentGrid.Children.Add(levelLabel);
                    ContentGrid.Children.Add(levelTextBox);
                }

                if (i < bendCount)
                {
                    TextBlock bendLabel = new TextBlock
                    {
                        Text = $"曲げ {i + 1}",
                        Margin = new Thickness(5),
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    TextBox bendTextBox = new TextBox
                    {
                        Height = 25,
                        Margin = new Thickness(5),
                        Padding = new Thickness(3),
                        BorderBrush = Brushes.Gray,
                        BorderThickness = new Thickness(1),
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Name = $"BendTextBox{i}",
                    };

                    TextBlock xOffsetLabel = new TextBlock
                    {
                        Text = "Xずれ",
                        Margin = new Thickness(5),
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    TextBox xOffsetTextBox = new TextBox
                    {
                        Height = 25,
                        Margin = new Thickness(5),
                        Padding = new Thickness(3),
                        BorderBrush = Brushes.Gray,
                        BorderThickness = new Thickness(1),
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Name = $"XOffsetTextBox{i}",
                    };

                    TextBlock yOffsetLabel = new TextBlock
                    {
                        Text = "Yずれ",
                        Margin = new Thickness(5),
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    TextBox yOffsetTextBox = new TextBox
                    {
                        Height = 25,
                        Margin = new Thickness(5),
                        Padding = new Thickness(3),
                        BorderBrush = Brushes.Gray,
                        BorderThickness = new Thickness(1),
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Name = $"YOffsetTextBox{i}",
                    };

                    Grid.SetRow(bendLabel, i);
                    Grid.SetColumn(bendLabel, 3);
                    Grid.SetRow(bendTextBox, i);
                    Grid.SetColumn(bendTextBox, 4);

                    Grid.SetRow(xOffsetLabel, i);
                    Grid.SetColumn(xOffsetLabel, 6);
                    Grid.SetRow(xOffsetTextBox, i);
                    Grid.SetColumn(xOffsetTextBox, 7);

                    Grid.SetRow(yOffsetLabel, i);
                    Grid.SetColumn(yOffsetLabel, 9);
                    Grid.SetRow(yOffsetTextBox, i);
                    Grid.SetColumn(yOffsetTextBox, 10);

                    ContentGrid.Children.Add(bendLabel);
                    ContentGrid.Children.Add(bendTextBox);
                    ContentGrid.Children.Add(xOffsetLabel);
                    ContentGrid.Children.Add(xOffsetTextBox);
                    ContentGrid.Children.Add(yOffsetLabel);
                    ContentGrid.Children.Add(yOffsetTextBox);
                }
            }
        }


        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            LevelValues.Clear();
            BendValues.Clear();
            XOffsets.Clear();
            YOffsets.Clear();

            for (int i = 0; i < levelCount; i++)
            {
                TextBox levelTextBox = ContentGrid.Children.OfType<TextBox>().FirstOrDefault(tb => tb.Name == $"LevelTextBox{i}");
                LevelValues.Add(levelTextBox?.Text ?? "");
            }

            for (int i = 0; i < bendCount; i++)
            {
                TextBox bendTextBox = ContentGrid.Children.OfType<TextBox>().FirstOrDefault(tb => tb.Name == $"BendTextBox{i}");
                BendValues.Add(bendTextBox?.Text ?? "");

                TextBox xOffsetTextBox = ContentGrid.Children.OfType<TextBox>().FirstOrDefault(tb => tb.Name == $"XOffsetTextBox{i}");
                TextBox yOffsetTextBox = ContentGrid.Children.OfType<TextBox>().FirstOrDefault(tb => tb.Name == $"YOffsetTextBox{i}");
                XOffsets.Add(xOffsetTextBox?.Text ?? "0");
                YOffsets.Add(yOffsetTextBox?.Text ?? "0");
            }


            Window parentWindow = Window.GetWindow(this);
            if (parentWindow != null)
            {
                parentWindow.DialogResult = true;
                parentWindow.Close();
            }

        }
    }
}