namespace Club.Shell;

/// <summary>
/// Повідомлення від адміністратора та сервера під час сеансу. Раніше це було окреме вікно,
/// яке треба було закривати; тепер — сповіщення в кутку екрана (див. <see cref="Toasts"/>).
/// Заголовок і значок підбираються за текстом: зміна часу, попередження про кінець сеансу
/// чи звичайне повідомлення адміністратора.
/// </summary>
public static class MessageWindow
{
    public static void ShowText(string text)
    {
        if (text.StartsWith("Адміністратор змінив ваш час", StringComparison.Ordinal))
        {
            // «Адміністратор змінив ваш час: −15 хв. Причина: …» → заголовок і решта окремо
            var added = text.Contains(": +", StringComparison.Ordinal);
            var details = text[(text.IndexOf(':') + 1)..].Trim();
            Toasts.Notify(added ? "Час додано" : "Час змінено", details, added ? Toasts.Kind.Ok : Toasts.Kind.Warn, 12);
        }
        else if (text.StartsWith("До кінця сеансу", StringComparison.Ordinal))
            Toasts.Notify("Час закінчується", text, Toasts.Kind.Warn, 15);
        else
            Toasts.Notify("Повідомлення адміністратора", text, Toasts.Kind.Info, 20);
    }
}
