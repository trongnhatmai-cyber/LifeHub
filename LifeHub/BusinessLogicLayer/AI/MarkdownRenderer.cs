using Ganss.Xss;
using Markdig;

namespace LifeHub.BusinessLogicLayer.AI
{
    public interface IMarkdownRenderer
    {
        string Render(string? markdown);
    }

    public sealed class MarkdownRenderer : IMarkdownRenderer
    {
        private static readonly MarkdownPipeline Pipeline =
            new MarkdownPipelineBuilder()
                .DisableHtml()
                .Build();

        private readonly HtmlSanitizer _sanitizer = new();

        public string Render(string? markdown)
        {
            if (string.IsNullOrWhiteSpace(markdown))
            {
                return string.Empty;
            }

            var html = Markdown.ToHtml(markdown, Pipeline);
            return _sanitizer.Sanitize(html);
        }
    }
}
