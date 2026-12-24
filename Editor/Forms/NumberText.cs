using System.Globalization;

namespace Diorama.Editor;

public static class NumberText
{
    public static double? Parse(string text, bool canBeNegative = false)
    {
        NumberStyles style = NumberStyles.AllowDecimalPoint | (canBeNegative ? NumberStyles.AllowLeadingSign : NumberStyles.None);
        return double.TryParse(text?.Trim().Replace(',', '.'), style, CultureInfo.InvariantCulture, out double number) ? number : null;
    }

    public static string Clean(string text) => text.Trim().Replace(',', '.');

    public static string Format(double number) => number.ToString("0.####", CultureInfo.InvariantCulture);
}
