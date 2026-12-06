using System.Text.RegularExpressions;
using Transliterator.Core.Services;
using Transliterator.Tests.DocsTests;
using Xunit;

namespace Transliterator.Tests.ServiceTests
{
    /// <summary>
    /// Технические данные отзыва (H3): браузер, время, версия, язык, анонимный номер
    /// и контакт по желанию — свёрнутой таблицей под сообщением. Страну вписывает
    /// функция обратной связи вместо прочерка.
    /// </summary>
    public class FeedbackContextTests
    {
        private const string Chrome =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

        private static FeedbackContext Context(string? contact = null, string userAgent = Chrome) => new(
            "0.2.0+62b282c",
            "ru",
            userAgent,
            "Europe/Moscow",
            new DateTimeOffset(2026, 12, 6, 9, 52, 0, TimeSpan.FromHours(3)),
            "a1b2c3d4",
            contact);

        [Fact]
        public void Body_FoldsTheDetailsUnderTheMessage()
        {
            var (_, body) = FeedbackMessage.Compose("Пропала хамза", context: Context());

            Assert.StartsWith("Пропала хамза\n\n<details>\n<summary>Технические данные</summary>", body);
            Assert.Contains("| Браузер | Chrome 131 · Windows 10/11 |", body);
            Assert.Contains(FeedbackMessage.CountryPlaceholder, body);
            Assert.Contains("| Время отправителя | 06.12.2026 09:52 (Europe/Moscow, UTC+03:00) |", body);
            Assert.Contains("| Версия приложения | 0.2.0+62b282c |", body);
            Assert.Contains("| Язык интерфейса | ru |", body);
            Assert.Contains("| Отправитель | `a1b2c3d4` |", body);
            Assert.Contains($"| Строка браузера | `{Chrome}` |", body);
            Assert.DoesNotContain("Как связаться", body);
            Assert.EndsWith("</details>\n\n<sub>Отправлено кнопкой обратной связи на странице транслитерации.</sub>", body);
        }

        [Fact]
        public void Body_ShowsTheContactInTheOpen()
        {
            var (_, body) = FeedbackMessage.Compose("Пропала хамза", context: Context(" @shora \n"));

            Assert.Contains("Пропала хамза\n\n**Как связаться:** @shora\n\n<details>", body);
        }

        [Fact]
        public void Body_KeepsTheAttachedPairAboveTheDetails()
        {
            var (_, body) = FeedbackMessage.Compose("Пропала хамза", "يَسْـَٔلُونَ", "йасалююн", Context());

            Assert.True(body.IndexOf("**Транслитерация**", StringComparison.Ordinal) < body.IndexOf("<details>", StringComparison.Ordinal));
        }

        [Fact]
        public void Body_DoesNotLetTheBrowserBreakTheTable()
        {
            var (_, body) = FeedbackMessage.Compose("x", context: Context("a|b\n`c` <d@e.f>", "Evil|Agent\n`x`"));

            Assert.Contains("**Как связаться:** a¦b 'c' &lt;d@e.f>", body);
            Assert.Contains("| Строка браузера | `Evil¦Agent 'x'` |", body);
        }

        [Fact]
        public void Body_WithEverythingAtItsLongest_FitsTheWorker()
        {
            var context = Context(new string('к', 500), new string('u', 5000)) with { TimeZone = new string('z', 50) };

            var (title, body) = FeedbackMessage.Compose(
                new string('ж', FeedbackMessage.MessageLength * 2),
                new string('ب', FeedbackMessage.AttachmentLength * 2),
                new string('б', FeedbackMessage.AttachmentLength * 2),
                context);

            Assert.InRange(title.Length, 1, FeedbackMessage.MaxTitleLength);
            Assert.InRange(body.Length, 1, FeedbackMessage.MaxBodyLength);
        }

        [Fact]
        public void Link_CarriesTheDetailsToo()
        {
            var draft = FeedbackLink.Build("Пропала хамза", context: Context());

            Assert.Contains(Uri.EscapeDataString("| Версия приложения | 0.2.0+62b282c |"), draft.Url);
        }

        /// <summary>Прочерк записан дважды — в ядре и в функции — и расходиться не должен.</summary>
        [Fact]
        public void CountryPlaceholder_MatchesTheWorker()
        {
            var worker = File.ReadAllText(Path.Combine(ReadmeTests.RepositoryRoot(), "feedback-worker", "src", "feedback.js"));
            var match = Regex.Match(worker, @"export const COUNTRY_PLACEHOLDER = ""([^""]*)"";");

            Assert.True(match.Success, "feedback.js has no COUNTRY_PLACEHOLDER");
            Assert.Equal(FeedbackMessage.CountryPlaceholder, match.Groups[1].Value);
        }

        [Theory]
        [InlineData(Chrome, "Chrome 131 · Windows 10/11")]
        [InlineData("Mozilla/5.0 (Linux; Android 14; SM-S918B) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/25.0 Chrome/121.0.0.0 Mobile Safari/537.36",
                    "Samsung Internet 25 · Android 14")]
        [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 17_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.5 Mobile/15E148 Safari/604.1",
                    "Safari 17.5 · iOS 17.5")]
        [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/131.0.6778.73 Mobile/15E148 Safari/604.1",
                    "Chrome 131 · iOS 18.1")]
        [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 YaBrowser/24.12.0.0 Safari/537.36",
                    "Yandex Browser 24 · Windows 10/11")]
        [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0",
                    "Edge 131 · Windows 10/11")]
        [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10.15; rv:133.0) Gecko/20100101 Firefox/133.0", "Firefox 133 · macOS")]
        [InlineData("Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 OPR/115.0.0.0",
                    "Opera 115 · Linux")]
        [InlineData("", "неизвестно")]
        [InlineData("curl/8.5.0", "неизвестно")]
        public void UserAgent_IsDescribedShortly(string userAgent, string expected)
        {
            Assert.Equal(expected, UserAgentInfo.Describe(userAgent));
        }

        [Fact]
        public void Time_WithoutAZone_KeepsTheOffset()
        {
            var context = Context() with { TimeZone = null, LocalTime = new DateTimeOffset(2026, 12, 6, 1, 5, 0, TimeSpan.FromMinutes(-210)) };

            Assert.Equal("06.12.2026 01:05 (UTC−03:30)", context.FormatTime());
        }

        [Theory]
        [InlineData(180, 180)]
        [InlineData(-300, -300)]
        [InlineData(100000, 14 * 60)]
        [InlineData(-100000, -12 * 60)]
        public void LocalNow_UsesTheBrowserOffset_WithinEarthlyBounds(int offset, int expected)
        {
            Assert.Equal(TimeSpan.FromMinutes(expected), FeedbackContext.LocalNow(offset).Offset);
        }

        [Fact]
        public void Visitor_IsRandomAndChecked()
        {
            var visitor = FeedbackContext.NewVisitor();

            Assert.True(FeedbackContext.IsVisitor(visitor));
            Assert.NotEqual(visitor, FeedbackContext.NewVisitor());
            Assert.False(FeedbackContext.IsVisitor(null));
            Assert.False(FeedbackContext.IsVisitor("zzzzzzzz"));
            Assert.False(FeedbackContext.IsVisitor("a1b2c3d4e5"));
        }
    }
}
