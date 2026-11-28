using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace EQX.MotionUIAppTest.Converters
{
    /// <summary>
    /// Converts bool to brush. True = TrueBrush (red), False = FalseBrush (gray).
    /// Pass ConverterParameter="Invert" to reverse the logic.
    /// </summary>
    public class BoolToBrushConverter : IValueConverter
    {
        public Brush TrueBrush { get; set; } = Brushes.Red;
        public Brush FalseBrush { get; set; } = Brushes.Gray;

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool flag = value is bool b && b;

            if (IsInvert(parameter))
                flag = !flag;

            return flag ? TrueBrush : FalseBrush;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }

        private static bool IsInvert(object? parameter)
        {
            if (parameter is not string text)
                return false;

            return text.Equals("Invert", StringComparison.OrdinalIgnoreCase)
                || text == "!"
                || text.Equals("False", StringComparison.OrdinalIgnoreCase);
        }
    }
}
