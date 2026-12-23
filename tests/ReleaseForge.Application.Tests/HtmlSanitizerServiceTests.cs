using System.Text.RegularExpressions;
using ReleaseForge.Infrastructure.Security;

namespace ReleaseForge.Application.Tests;

public class HtmlSanitizerServiceTests
{
    private static string Sanitize(string html) => new HtmlSanitizerService().Sanitize(html);

    [Fact]
    public void Sanitize_KeepsTheTagsAndAttributesTheEditorEmits()
    {
        var html =
            "<div><p>Hello <strong>world</strong> <em>now</em> <u>underlined</u> <b>bold</b> <i>italic</i></p>" +
            "<h3>Heading 3</h3><h4>Heading 4</h4>" +
            "<ul><li>One</li></ul><ol><li>Two</li></ol>" +
            "<blockquote>Quoted</blockquote><pre><code>var x = 1;</code></pre>" +
            "<p><a href=\"https://example.com/docs\" target=\"_blank\" rel=\"noopener noreferrer\" title=\"Docs\">link</a><br>" +
            "<span>span text</span></p></div>";

        var sanitized = Sanitize(html);

        Assert.Contains("<div>", sanitized);
        Assert.Contains("<p>", sanitized);
        Assert.Contains("<strong>", sanitized);
        Assert.Contains("<em>", sanitized);
        Assert.Contains("<u>", sanitized);
        Assert.Contains("<b>", sanitized);
        Assert.Contains("<i>", sanitized);
        Assert.Contains("<h3>", sanitized);
        Assert.Contains("<h4>", sanitized);
        Assert.Contains("<ul>", sanitized);
        Assert.Contains("<ol>", sanitized);
        Assert.Contains("<li>", sanitized);
        Assert.Contains("<blockquote>", sanitized);
        Assert.Contains("<pre>", sanitized);
        Assert.Contains("<code>", sanitized);
        Assert.Contains("<br>", sanitized);
        Assert.Contains("<span>", sanitized);
        Assert.Contains("href=\"https://example.com/docs\"", sanitized);
        Assert.Contains("target=\"_blank\"", sanitized);
        Assert.Contains("rel=\"noopener noreferrer\"", sanitized);
        Assert.Contains("title=\"Docs\"", sanitized);
    }

    [Fact]
    public void Sanitize_KeepsInlineImagesAsAttachmentUrlsAndHttpUrls()
    {
        var html =
            "<p>See below</p>" +
            "<img src=\"/api/deployment-tracker/attachments/11111111-1111-1111-1111-111111111111/content\" alt=\"capture\">" +
            "<img src=\"https://cdn.example.com/shot.png\" width=\"640\" height=\"480\">";

        var sanitized = Sanitize(html);

        Assert.Contains("<img", sanitized);
        Assert.Contains(
            "src=\"/api/deployment-tracker/attachments/11111111-1111-1111-1111-111111111111/content\"",
            sanitized);
        Assert.Contains("alt=\"capture\"", sanitized);
        Assert.Contains("src=\"https://cdn.example.com/shot.png\"", sanitized);
        Assert.Contains("width=\"640\"", sanitized);
        Assert.Contains("height=\"480\"", sanitized);
    }

    [Fact]
    public void Sanitize_KeepsBase64RasterDataImages()
    {
        var html =
            "<p>Inline shot</p>" +
            "<img src=\"data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAAB\" alt=\"pixel\">" +
            "<img src=\"data:image/jpeg;base64,/9j/4AAQSkZJRg==\">";

        var sanitized = Sanitize(html);

        Assert.Contains("data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAAB", sanitized);
        Assert.Contains("data:image/jpeg;base64,/9j/4AAQSkZJRg==", sanitized);
        Assert.Contains("alt=\"pixel\"", sanitized);
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<SCRIPT src=\"https://evil.example/x.js\"></SCRIPT>")]
    [InlineData("<img src=x onerror=alert(1)>")]
    [InlineData("<img src=\"/api/deployment-tracker/attachments/11111111-1111-1111-1111-111111111111/content\" onerror=\"alert(1)\">")]
    [InlineData("<a href=\"javascript:alert(1)\">click</a>")]
    [InlineData("<div onclick=\"alert(1)\">click</div>")]
    [InlineData("<p style=\"background:url(javascript:alert(1))\">styled</p>")]
    [InlineData("<iframe src=\"https://evil.example/\"></iframe>")]
    [InlineData("<svg onload=\"alert(1)\"></svg>")]
    [InlineData("<object data=\"javascript:alert(1)\"></object>")]
    [InlineData("<form action=\"https://evil.example\"><input name=\"x\"></form>")]
    [InlineData("<style>body{background:url(javascript:alert(1))}</style>")]
    [InlineData("<a href=\"data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==\">data link</a>")]
    [InlineData("<img src=\"data:image/svg+xml;base64,PHN2ZyBvbmxvYWQ9YWxlcnQoMSk+\" alt=\"svg\">")]
    [InlineData("<p>hello</p><script>alert('xss')</script><p>world</p>")]
    public void Sanitize_StripsXssPayloads(string payload)
    {
        var sanitized = Sanitize(payload);

        Assert.DoesNotMatch(new Regex(@"<\s*(script|style|iframe|svg|object|form|input)\b", RegexOptions.IgnoreCase), sanitized);
        Assert.DoesNotMatch(new Regex(@"\son\w+\s*=", RegexOptions.IgnoreCase), sanitized);
        Assert.DoesNotContain("javascript:", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("data:text/html", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("data:image/svg", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("alert(", sanitized);
    }

    [Fact]
    public void Sanitize_KeepsSafeTextWhileRemovingExecutableContent()
    {
        var sanitized = Sanitize("<p>Hello <script>evil()</script>world</p><img src=x onerror=steal()>");

        Assert.Contains("Hello", sanitized);
        Assert.Contains("world", sanitized);
        Assert.DoesNotContain("evil()", sanitized);
        Assert.DoesNotContain("onerror", sanitized);
        Assert.DoesNotContain("steal()", sanitized);
    }
}
