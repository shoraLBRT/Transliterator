using System.Globalization;
using System.Text.RegularExpressions;

namespace Transliterator.Core.Services
{
    /// <summary>
    /// Что страница прикладывает к отзыву сверх написанного (H3): без этого по issue
    /// не понять, в каком браузере и в какой версии приложения случилась ошибка, и не
    /// отличить три отзыва одного человека от отзывов троих. Всё здесь видно в issue
    /// всем — поэтому ни адреса, ни местоположения точнее страны (страну вписывает
    /// функция обратной связи, страница её не знает).
    /// </summary>
    /// <param name="Version">Версия сборки: номер и коммит после «+».</param>
    /// <param name="Language">Язык интерфейса страницы.</param>
    /// <param name="UserAgent">Строка браузера как есть.</param>
    /// <param name="TimeZone">Часовой пояс браузера, например <c>Europe/Moscow</c>; может быть пустым.</param>
    /// <param name="LocalTime">Время отправки по часам отправителя.</param>
    /// <param name="Visitor">Анонимный номер браузера — случайный, хранится у человека.</param>
    /// <param name="Contact">Как связаться для ответа — если человек сам его оставил.</param>
    public sealed record FeedbackContext(
        string Version,
        string Language,
        string UserAgent,
        string? TimeZone,
        DateTimeOffset LocalTime,
        string Visitor,
        string? Contact = null)
    {
        /// <summary>Потолок поля «как связаться» — и на странице, и в тексте issue.</summary>
        public const int ContactLength = 100;

        /// <summary>Строка браузера длиннее — уже не браузер; в issue она обрезается.</summary>
        public const int UserAgentLength = 400;

        /// <summary>Длина анонимного номера.</summary>
        public const int VisitorLength = 8;

        /// <summary>Новый анонимный номер: случайные знаки, ни из чего не выводятся.</summary>
        public static string NewVisitor() => Guid.NewGuid().ToString("N")[..VisitorLength];

        /// <summary>Сохранённый номер годится, только если он такой, какой выдаёт <see cref="NewVisitor"/>.</summary>
        public static bool IsVisitor(string? value) =>
            value is { Length: VisitorLength } && value.All(Uri.IsHexDigit);

        /// <summary>
        /// Время по часам отправителя: сейчас и сдвиг его пояса от UTC — то, что
        /// браузер отдаёт как <c>-new Date().getTimezoneOffset()</c>.
        /// </summary>
        public static DateTimeOffset LocalNow(int offsetMinutes)
        {
            // Сдвиги на Земле — от −12 до +14 часов; что за ними, то от испорченного браузера.
            var offset = TimeSpan.FromMinutes(Math.Clamp(offsetMinutes, -12 * 60, 14 * 60));
            return DateTimeOffset.UtcNow.ToOffset(offset);
        }

        /// <summary>Время для issue: «06.12.2026 09:52 (Europe/Moscow, UTC+03:00)».</summary>
        public string FormatTime()
        {
            var time = LocalTime.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
            var offset = LocalTime.Offset;
            var utc = $"UTC{(offset < TimeSpan.Zero ? "−" : "+")}{offset.Duration():hh\\:mm}";

            return string.IsNullOrWhiteSpace(TimeZone)
                ? $"{time} ({utc})"
                : $"{time} ({TimeZone.Trim()}, {utc})";
        }
    }

    /// <summary>
    /// Браузер и система из строки браузера — коротко, для человека: «Chrome 131 ·
    /// Android 14». Полную строку issue тоже хранит, это только подпись к ней.
    /// Порядок проверок важен: Edge, Opera, Яндекс и Samsung называют себя ещё
    /// и Chrome, а Chrome — ещё и Safari.
    /// </summary>
    public static class UserAgentInfo
    {
        private static readonly (string Name, Regex Pattern)[] Browsers =
        {
            ("Yandex Browser", new Regex(@"YaBrowser/(\d+)")),
            ("Edge", new Regex(@"Edg(?:e|A|iOS)?/(\d+)")),
            ("Opera", new Regex(@"(?:OPR|OPT)/(\d+)")),
            ("Samsung Internet", new Regex(@"SamsungBrowser/(\d+)")),
            ("Firefox", new Regex(@"(?:Firefox|FxiOS)/(\d+)")),
            ("Chrome", new Regex(@"(?:Chrome|CriOS)/(\d+)")),
            ("Safari", new Regex(@"Version/(\d+(?:\.\d+)?).*Safari/")),
        };

        public static string Describe(string? userAgent)
        {
            if (string.IsNullOrWhiteSpace(userAgent))
                return "неизвестно";

            var browser = Browser(userAgent);
            var system = System(userAgent);

            return (browser, system) switch
            {
                (null, null) => "неизвестно",
                (null, _) => system!,
                (_, null) => browser,
                _ => $"{browser} · {system}",
            };
        }

        private static string? Browser(string userAgent)
        {
            foreach (var (name, pattern) in Browsers)
            {
                var match = pattern.Match(userAgent);
                if (match.Success)
                    return $"{name} {match.Groups[1].Value}";
            }

            return null;
        }

        private static string? System(string userAgent)
        {
            // iPadOS 13+ выдаёт себя за Mac; отличить его по строке нельзя.
            if (Regex.Match(userAgent, @"(iPhone|iPad|iPod).*? OS (\d+)(?:_(\d+))?") is { Success: true } apple)
                return $"{(apple.Groups[1].Value == "iPad" ? "iPadOS" : "iOS")} {apple.Groups[2].Value}"
                       + (apple.Groups[3].Success ? $".{apple.Groups[3].Value}" : string.Empty);

            if (Regex.Match(userAgent, @"Android (\d+(?:\.\d+)?)") is { Success: true } android)
                return $"Android {android.Groups[1].Value}";
            if (userAgent.Contains("Android", StringComparison.Ordinal))
                return "Android";

            if (Regex.Match(userAgent, @"Windows NT (\d+\.\d+)") is { Success: true } windows)
                return windows.Groups[1].Value switch
                {
                    // Windows 11 называет себя так же, как 10.
                    "10.0" => "Windows 10/11",
                    "6.3" => "Windows 8.1",
                    "6.2" => "Windows 8",
                    "6.1" => "Windows 7",
                    var other => $"Windows NT {other}",
                };

            if (userAgent.Contains("CrOS", StringComparison.Ordinal))
                return "ChromeOS";
            if (userAgent.Contains("Mac OS X", StringComparison.Ordinal))
                return "macOS";
            if (userAgent.Contains("Linux", StringComparison.Ordinal))
                return "Linux";

            return null;
        }
    }
}
