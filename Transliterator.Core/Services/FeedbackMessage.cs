using System.Text;

namespace Transliterator.Core.Services
{
    /// <summary>
    /// Заголовок и текст issue, которое заводит кнопка обратной связи. Один формат
    /// на оба пути отправки: ссылкой на форму GitHub (H1, <see cref="FeedbackLink"/>)
    /// и через функцию обратной связи (H3), — иначе issue одного и того же отзыва
    /// выглядели бы по-разному в зависимости от того, как он дошёл.
    /// </summary>
    public static class FeedbackMessage
    {
        public const string TitlePrefix = "Отзыв со страницы";

        /// <summary>Заголовок issue — начало первой строки сообщения, не длиннее этого.</summary>
        public const int TitleLength = 60;

        /// <summary>Потолок сообщения — то, что поле панели даёт написать.</summary>
        public const int MessageLength = 1000;

        /// <summary>
        /// Потолок каждой половины приложенной пары. Ссылке хватает и меньшего (её
        /// режет <see cref="FeedbackLink"/>), а функции нужна граница, чтобы чужой
        /// запрос не заводил issue по мегабайту.
        /// </summary>
        public const int AttachmentLength = 5000;

        /// <summary>
        /// Потолок текста, который принимает функция обратной связи
        /// (<c>MAX_BODY_LENGTH</c> в <c>feedback-worker/src/feedback.js</c>, сверяется
        /// тестом). С запасом над самым длинным, что даёт <see cref="Compose"/>.
        /// </summary>
        public const int MaxBodyLength = 13000;

        /// <summary>Потолок заголовка там же (<c>MAX_TITLE_LENGTH</c>).</summary>
        public const int MaxTitleLength = 120;

        private const string Ellipsis = "…";

        /// <summary>
        /// Строка «Страна» в технических данных, пока страну не вписала функция обратной
        /// связи: страница её не знает, а функция видит, откуда пришёл запрос, и заменяет
        /// эту строку (<c>COUNTRY_PLACEHOLDER</c> в <c>feedback-worker/src/feedback.js</c>,
        /// сверяется тестом). По ссылке на форму GitHub отзыв идёт мимо функции — там
        /// так и остаётся прочерк.
        /// </summary>
        public const string CountryPlaceholder = "| Страна | — |";

        private const string Signature = "<sub>Отправлено кнопкой обратной связи на странице транслитерации.</sub>";

        /// <summary>
        /// Заголовок и текст целиком, без подгонки под длину ссылки. Вход и вывод
        /// транслитерации прикладываются, только если переданы оба: без пары баг
        /// не воспроизвести. <paramref name="context"/> — технические данные страницы.
        /// </summary>
        public static (string Title, string Body) Compose(string message, string? arabic = null, string? transliteration = null,
                                                          FeedbackContext? context = null)
        {
            message = Clip(message.Trim(), MessageLength);

            if (string.IsNullOrWhiteSpace(arabic) || string.IsNullOrWhiteSpace(transliteration))
                return (Title(message), Body(message, null, null, context));

            return (Title(message), Body(message,
                Clip(arabic.Trim(), AttachmentLength),
                Clip(transliteration.Trim(), AttachmentLength),
                context));
        }

        public static string Title(string message)
        {
            var line = message.Trim().Split('\n', 2)[0].Trim();
            if (line.Length == 0)
                return TitlePrefix;

            return $"{TitlePrefix}: {Clip(line, TitleLength)}";
        }

        /// <summary>Текст issue; пара прикладывается, когда обе её половины не <c>null</c>.</summary>
        public static string Body(string message, string? arabic, string? transliteration, FeedbackContext? context = null)
        {
            var body = new StringBuilder(message);

            if (arabic is not null && transliteration is not null)
            {
                if (body.Length > 0)
                    body.Append("\n\n");

                body.Append("**Текст из поля**\n\n```text\n").Append(arabic).Append("\n```\n\n")
                    .Append("**Транслитерация**\n\n```text\n").Append(transliteration).Append("\n```");
            }

            if (context is not null)
                AppendContext(body, context);

            body.Append("\n\n").Append(Signature);
            return body.ToString();
        }

        /// <summary>
        /// Контакт — на виду, он для ответа. Остальное свёрнуто под «Технические
        /// данные»: читать отзыв оно не мешает, а для разбора ошибки под рукой.
        /// </summary>
        private static void AppendContext(StringBuilder body, FeedbackContext context)
        {
            if (!string.IsNullOrWhiteSpace(context.Contact))
            {
                if (body.Length > 0)
                    body.Append("\n\n");

                body.Append("**Как связаться:** ").Append(Cell(Clip(context.Contact.Trim(), FeedbackContext.ContactLength)));
            }

            if (body.Length > 0)
                body.Append("\n\n");

            var userAgent = Clip(context.UserAgent.Trim(), FeedbackContext.UserAgentLength);

            body.Append("<details>\n<summary>Технические данные</summary>\n\n")
                .Append("| | |\n|---|---|\n")
                .Append("| Браузер | ").Append(Cell(UserAgentInfo.Describe(userAgent))).Append(" |\n")
                .Append(CountryPlaceholder).Append('\n')
                .Append("| Время отправителя | ").Append(Cell(context.FormatTime())).Append(" |\n")
                .Append("| Версия приложения | ").Append(Cell(context.Version)).Append(" |\n")
                .Append("| Язык интерфейса | ").Append(Cell(context.Language)).Append(" |\n")
                .Append("| Отправитель | `").Append(Code(context.Visitor)).Append("` |\n")
                .Append("| Строка браузера | `").Append(Code(userAgent)).Append("` |\n")
                .Append("\n</details>");
        }

        /// <summary>
        /// Значение для ячейки таблицы и строки текста: без переводов строк, без «|»,
        /// который разорвал бы ячейку, и без обратных кавычек, которые разорвали бы код.
        /// Пишут его браузер и человек — доверять разметке в нём нельзя.
        /// </summary>
        private static string Cell(string value) => Code(value).Replace("<", "&lt;");

        /// <summary>То же для значения в обратных кавычках: там «&lt;» и так виден как есть.</summary>
        private static string Code(string value) =>
            value.ReplaceLineEndings(" ").Replace('|', '¦').Replace('`', '\'').Trim();

        /// <summary>
        /// Обрезает до <paramref name="cap"/> знаков с многоточием. Суррогатную пару
        /// не рвёт: половинка эмодзи — неверный UTF-8, и кодирование ссылки падает.
        /// </summary>
        public static string Clip(string text, int cap)
        {
            if (text.Length <= cap)
                return text;

            if (cap > 0 && char.IsHighSurrogate(text[cap - 1]))
                cap--;

            return text[..cap].TrimEnd() + Ellipsis;
        }
    }
}
