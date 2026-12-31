using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Zack
{
    static class CursorShapes
    {
        /// <summary>Draws a terminal cursor the size of one character cell.</summary>
        public static FrameworkElement Draw(string shape, Brush brush, double width, double height)
        {
            var cell = new Grid { Width = width, Height = height, HorizontalAlignment = HorizontalAlignment.Left };
            switch (shape)
            {
                case "filledBox":
                    cell.Children.Add(new Rectangle { Fill = brush });
                    break;
                case "emptyBox":
                    cell.Children.Add(new Rectangle { Stroke = brush, StrokeThickness = 1 });
                    break;
                case "underscore":
                    cell.Children.Add(Line(brush, 0));
                    break;
                case "doubleUnderscore":
                    cell.Children.Add(Line(brush, 0));
                    cell.Children.Add(Line(brush, 4));
                    break;
                case "vintage":
                    cell.Children.Add(new Rectangle { Fill = brush, Height = height / 4, VerticalAlignment = VerticalAlignment.Bottom });
                    break;
                default:
                    cell.Children.Add(new Rectangle { Fill = brush, Width = 1.5, HorizontalAlignment = HorizontalAlignment.Left });
                    break;
            }
            return cell;
        }

        static Rectangle Line(Brush brush, double offset)
        {
            return new Rectangle
            {
                Fill = brush,
                Height = 1.5,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, offset)
            };
        }
    }
}
