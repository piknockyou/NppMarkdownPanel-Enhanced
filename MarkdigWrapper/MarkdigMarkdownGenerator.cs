using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.SyntaxHighlighting;
using MarkdigWrapper.Markdig.YamlFrontMatter;
using Ganss.Xss;

namespace MarkdigWrapper
{
    public class MarkdigMarkdownGenerator
    {
        private static readonly HtmlSanitizer htmlSanitizer = new HtmlSanitizer();

        // Matches \(...\) and \[...\] math delimiters so they can be rewritten into the
        // $...$ / $$...$$ form before Markdig parses the text (Markdown would otherwise
        // strip the backslashes as escapes and the math could never be rendered).
        // Fenced code blocks and inline code spans are matched first and left untouched.
        private static readonly Regex latexDelimiterRegex = new Regex(
            @"(?<fence>^(?:```|~~~)[^\n]*\n(?:[\s\S]*?)(?:^(?:```|~~~)[^\n]*$|\z))" +
            @"|(?<code>`[^`\r\n]*`)" +
            @"|(?<disp>(?<!\\)\\\[(?<dcontent>[\s\S]*?)(?<!\\)\\\])" +
            @"|(?<inl>(?<!\\)\\\((?<icontent>[^\r\n]*?)(?<!\\)\\\))",
            RegexOptions.Multiline);

        public MarkdigMarkdownGenerator()
        {
            htmlSanitizer.AllowedAttributes.Add("data-line");
            htmlSanitizer.AllowedAttributes.Add("class");
            htmlSanitizer.AllowedAttributes.Add("id");
            htmlSanitizer.AllowedSchemes.Add("file");
            htmlSanitizer.AllowedSchemes.Add("data");
            // Full-HTML widgets: an interactive document pasted into the markdown
            // (sliders, buttons, inline SVG chart, external stylesheet link)
            // must survive the sanitizer like in a standalone browser.
            // <style> and <script> blocks bypass it byte-identical (see
            // ExtractRawBlocks); event handler attributes stay stripped, so
            // interaction uses addEventListener like any modern page.
            foreach (var tag in new[]
            {
                "style", "script", "link", "meta", "title",
                "html", "head", "body",
                "input", "button",
                "svg", "defs", "marker", "path", "line", "text",
                "circle", "rect", "g", "use", "symbol",
            }) htmlSanitizer.AllowedTags.Add(tag);
            foreach (var attribute in new[]
            {
                "style", "type", "rel", "href", "src",
                "charset", "name", "content",
                "min", "max", "step", "value",
                "viewBox", "refX", "refY",
                "markerWidth", "markerHeight", "orient",
                "d", "fill", "stroke", "stroke-width",
                "stroke-linecap", "stroke-linejoin",
                "stroke-dasharray", "stroke-opacity",
                "fill-opacity", "text-anchor",
                "dominant-baseline", "font-size", "font-weight",
                "marker-end", "marker-start", "transform",
                "role", "aria-label", "aria-hidden",
                "width", "height", "target", "xmlns",
            }) htmlSanitizer.AllowedAttributes.Add(attribute);
        }

        public string ConvertToHtml(string markDownText, string filepath, bool supportEscapeCharsInUris)
        {
            var sb = new StringBuilder();
            var htmlWriter = new StringWriter(sb);
            var htmlRenderer = new HtmlRenderer(htmlWriter);

            var pipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                // YamlFrontMatter block needs to be parsed with UseYamlFrontMatter()
                // and is then rendered as code block with UseRenderYamlFrontMatterAsCodeBlock()
                .UseYamlFrontMatter()
                .UseRenderYamlFrontMatterAsCodeBlock()
                // Syntax Highlighting
                .UseSyntaxHighlighting()
                .UsePreciseSourceLocation()
                .Build();
            try
            {
                if (filepath != null)
                {
                    htmlRenderer.BaseUrl = new Uri(filepath);
                }
                else
                {
                    htmlRenderer.BaseUrl = null;
                }
            }
            catch (Exception e)
            {
                if (e != null) { }
            }
            sb.Clear();

            var result = "";

            try
            {
                markDownText = ConvertLatexMathDelimiters(markDownText);
                var document = Markdown.Parse(markDownText, pipeline, null);

                SetLineNoAttributeOnAllBlocks(document);

                pipeline.Setup(htmlRenderer);
                htmlRenderer.Render(document);

                htmlWriter.Flush();
                result = sb.ToString();
                result = FixFragmentLinks(result);
                if (filepath != null) result = ResolveRelativePaths(result, filepath);
            }
            catch (Exception e)
            {
                result = e.Message;
            }

            if (supportEscapeCharsInUris) result = UnescapeImageUris(result);
            if (supportEscapeCharsInUris) result = UnescapeAnchorUris(result);
            result = ExtractRawBlocks(result, out var rawBlocks);
            result = htmlSanitizer.Sanitize(result);
            result = InlineLocalImages(result);
            result = RestoreRawBlocks(result, rawBlocks);
            return result;
        }

        /// <summary>
        /// Lifts document <style> and <script> blocks out before sanitizing and
        /// returns placeholders in their place. The CSS sanitizer would otherwise
        /// drop custom property declarations and @keyframes, and script text with
        /// markup inside string literals would not survive the round trip.
        /// Restored byte-identical afterwards (see RestoreRawBlocks), so widgets
        /// render exactly like in a standalone browser.
        /// </summary>
        private static readonly Regex rawBlockRegex = new Regex(
            @"<(style|script)\b[^>]*>[\s\S]*?</\1\s*>",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static string ExtractRawBlocks(string html, out List<string> blocks)
        {
            var found = new List<string>();
            var result = rawBlockRegex.Replace(html, m =>
            {
                found.Add(m.Value);
                return "<div id=\"npp-raw-block-" + (found.Count - 1) + "\"></div>";
            });
            blocks = found;
            return result;
        }

        private static string RestoreRawBlocks(string html, List<string> blocks)
        {
            for (int i = 0; i < blocks.Count; i++)
            {
                html = html.Replace("<div id=\"npp-raw-block-" + i + "\"></div>", blocks[i]);
            }
            return html;
        }

        /// <summary>
        /// Rewrites \(...\) and \[...\] math delimiters into $...$ / $$...$$ so that the
        /// renderer's JavaScript sees them. Markdown would otherwise treat the backslashes
        /// as escapes and strip them. Fenced code blocks and inline code spans are kept
        /// verbatim; already-escaped delimiters (double backslash) are not touched.
        /// </summary>
        private static string ConvertLatexMathDelimiters(string markdown)
        {
            if (String.IsNullOrEmpty(markdown)) return markdown;
            if (markdown.IndexOf("\\(", StringComparison.Ordinal) < 0 &&
                markdown.IndexOf("\\[", StringComparison.Ordinal) < 0) return markdown;

            return latexDelimiterRegex.Replace(markdown, match =>
            {
                if (match.Groups["disp"].Success) return "$$" + match.Groups["dcontent"].Value + "$$";
                if (match.Groups["inl"].Success) return "$" + match.Groups["icontent"].Value + "$";
                return match.Value;
            });
        }

        private void SetLineNoAttributeOnAllBlocks(ContainerBlock rootBlock)
        {
            foreach (var childBlock in rootBlock)
            {
                if (childBlock is ContainerBlock)
                {
                    SetLineNoAttributeOnAllBlocks(childBlock as ContainerBlock);
                }
                var attributes = childBlock.GetAttributes();
                attributes.AddProperty("data-line", childBlock.Line.ToString());
                childBlock.SetAttributes(attributes);
            }

        }

        private string UnescapeImageUris(string html)
        {
            // Unescape URI with % characters for non - US - ASCII characters in order to workaround
            // a bug under IE/Edge with local file links containing non US-ASCII chars.
            //               using System.Text.RegularExpressions;
            //string inp = " * %25%20x : `<img src=\"file:///C:/tmp/test%20nonAscii%20path/A%C4%85C%C4%87E/A%C4%84%2520(2).png\" />`";
            //outp:          * %25%20x : `<img src="file:///C:/tmp/test nonAscii path/AąCćE/AĄ%20(2).png" />`
            Regex regex = new Regex("src=\"file:///[^\"]+");
            return regex.Replace(html, m =>
            {
                return Uri.UnescapeDataString(m.Value);
            });
        }

        private string UnescapeAnchorUris(string html)
        {
            // Unescape URI with % characters for non - US - ASCII characters in order to workaround
            // a bug under IE/Edge with local file links containing non US-ASCII chars.
            //               using System.Text.RegularExpressions;
            Regex regex = new Regex("href=\"file:///[^\"]+");
            return regex.Replace(html, m =>
            {
                return Uri.UnescapeDataString(m.Value);
            });
        }

        /// <summary>
        /// Markdig resolves fragment-only links (#anchor) against BaseUrl,
        /// producing file:///path/%23anchor. Convert them back to #anchor.
        /// </summary>
        private string FixFragmentLinks(string html)
        {
            var regex = new Regex("href=\"file:///[^\"]*%23([^\"]+)\"");
            return regex.Replace(html, m =>
            {
                return "href=\"#" + m.Groups[1].Value + "\"";
            });
        }

        private string ResolveRelativePaths(string html, string baseFilePath)
        {
            if (string.IsNullOrEmpty(baseFilePath)) return html;

            string baseDir;
            try
            {
                baseDir = Path.GetDirectoryName(baseFilePath);
                if (string.IsNullOrEmpty(baseDir)) return html;
            }
            catch
            {
                return html;
            }

            var regex = new Regex(
                @"(src|href)\s*=\s*[""']((?!\s*(?:https?|ftp|file|data|about|mailto|javascript):|//)[^""']+)[""']",
                RegexOptions.IgnoreCase
            );

            return regex.Replace(html, match =>
            {
                var attribute = match.Groups[1].Value;
                var relativePath = match.Groups[2].Value;

                if (string.IsNullOrWhiteSpace(relativePath) || relativePath.StartsWith("#"))
                    return match.Value;

                try
                {
                    var absolutePath = Path.GetFullPath(Path.Combine(baseDir, relativePath));
                    return attribute + "=\"file:///" + absolutePath.Replace('\\', '/') + "\"";
                }
                catch
                {
                    return match.Value;
                }
            });
        }

        private string InlineLocalImages(string html)
        {
            // Inline local image files as base64 data URIs so that images resolve
            // regardless of their location relative to the document folder (the
            // WebView2 virtual host only covers the document folder, so images
            // in parent/absolute folders would otherwise fail to load). This also
            // makes the preview fully offline and the exported HTML self-contained.
            var regex = new Regex(@"src\s*=\s*\x22(file:///[^\x22]+)\x22", RegexOptions.IgnoreCase);
            return regex.Replace(html, m =>
            {
                var src = m.Groups[1].Value;
                try
                {
                    var uri = new Uri(src);
                    var localPath = uri.LocalPath;
                    if (string.IsNullOrEmpty(localPath) || !File.Exists(localPath))
                        return m.Value;
                    var fi = new FileInfo(localPath);
                    if (fi.Length > 5 * 1024 * 1024)
                        return m.Value;
                    var mime = MimeFromExtension(fi.Extension.ToLowerInvariant());
                    if (mime == null)
                        return m.Value;
                    var bytes = File.ReadAllBytes(localPath);
                    var b64 = Convert.ToBase64String(bytes);
                    return "src=\"data:" + mime + ";base64," + b64 + "\"";
                }
                catch
                {
                    return m.Value;
                }
            });
        }

        private static string MimeFromExtension(string ext)
        {
            switch (ext)
            {
                case ".png": return "image/png";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".gif": return "image/gif";
                case ".webp": return "image/webp";
                case ".svg": return "image/svg+xml";
                case ".bmp": return "image/bmp";
                case ".ico": return "image/x-icon";
                case ".tif":
                case ".tiff": return "image/tiff";
                default: return null;
            }
        }
    }
}
