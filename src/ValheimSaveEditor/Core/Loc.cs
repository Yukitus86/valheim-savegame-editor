namespace VSE.Core;

/// <summary>Tiny two-language helper. English is the main language, German switchable at runtime.</summary>
public static class Loc
{
    public static bool En { get; private set; } = true;
    public static event Action Changed;

    public static void Set(bool english)
    {
        if (En == english) return;
        En = english;
        Changed?.Invoke();
    }

    public static string T(string de, string en) => En ? en : de;

    public static System.Globalization.CultureInfo Cur => En ? System.Globalization.CultureInfo.GetCultureInfo("en-US") : System.Globalization.CultureInfo.GetCultureInfo("de-DE");

    public static string N(double v, int dec = 0) => v.ToString("N" + dec, Cur);

    public static string Short(double v)
    {
        string[] de = { "", " Tsd.", " Mio.", " Mrd." };
        string[] en = { "", "K", "M", "B" };
        int i = 0; double a = Math.Abs(v);
        while (a >= 1000 && i < 3) { a /= 1000; v /= 1000; i++; }
        return v.ToString(i == 0 ? "N0" : "0.#", Cur) + (En ? en[i] : de[i]);
    }

    public static string Duration(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        if (t.TotalDays >= 1) return $"{(int)t.TotalDays} d {t.Hours} h";
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} min" : $"{t.Minutes} min {t.Seconds:00} s";
    }

    public static string Distance(double m) => m >= 1000 ? (m / 1000).ToString("0.0", Cur) + " km" : m.ToString("N0", Cur) + " m";
}
