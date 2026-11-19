using System.Text;

namespace DungeonCrawler.TestCore.Sites;

/// <summary>
/// Generates a website shaped like a small content site: a home page, static pages, sections with paginated listings and articles,
/// plus links to files, redirects and broken links. The content depends only on a fixed seed and the base URL.
/// </summary>
public sealed class TestSiteGenerator
{
    private const int Seed = 1;
    private const string HtmlContentType = "text/html; charset=utf-8";
    private const string FileContentType = "application/pdf";
    private const int SectionCount = 10;
    private const int ListingPagesPerSection = 4;
    private const int ArticlesPerListingPage = 11;
    private const int ArticlesPerSection = ListingPagesPerSection * ArticlesPerListingPage;
    private const int ArticleCount = SectionCount * ArticlesPerSection;
    private const int LatestArticlesOnHomePage = 20;
    private const int MinBodyLinksPerArticle = 20;
    private const int MaxBodyLinksPerArticle = 40;
    private const int RelatedLinksPerArticle = 6;
    private const int ExternalLinksPerArticle = 3;
    private const int FileCount = 10;
    private const int RedirectCount = 10;
    private const int BrokenLinkCount = 10;
    private const int FileSize = 20_000;
    private const int PageSize = 20_000;
    private const int MinArticleSize = 20_000;
    private const int MaxArticleSize = 60_000;
    private const int FooterSize = 2_000;

    private TestSiteGenerator(Uri baseUrl)
    {
        Origin = baseUrl.GetLeftPart(UriPartial.Authority);
        Random = new Random(Seed);
        InlineStyle = CreateInlineStyle();
        InlineScript = CreateInlineScript();
    }

    private static string[] StaticPageNames { get; } = ["about", "contact", "privacy", "terms", "careers", "press", "help", "faq", "sitemap", "accessibility"];

    private static string[] Words { get; } =
        ("the of and to in is was for on that with as by at from this be are or an which have not has were but they their more one all can also its " +
         "other new first time people year been would two after into most only where over such between many some these through during under while " +
         "system crawler page link market report energy policy service network design council research project develop quality support history")
        .Split(' ');

    private string Origin { get; }

    private Random Random { get; }

    private string InlineStyle { get; }

    private string InlineScript { get; }

    private Dictionary<string, TestSiteResponse> Responses { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Generates the site for a server at the given base URL.
    /// </summary>
    /// <param name="baseUrl">The base URL of the server; absolute internal links point to it.</param>
    /// <returns>The generated site.</returns>
    public static TestSite Generate(Uri baseUrl)
    {
        ArgumentNullException.ThrowIfNull(baseUrl);

        return new TestSiteGenerator(baseUrl).Build();
    }

    private static string Anchor(string href, string text) =>
        $"<a class=\"link\" title=\"{text}\" href=\"{href}\" data-track=\"nav\">{text}</a>\n";

    private static string SectionPath(int section) => $"/section-{section}";

    private static string SectionTitle(int section) => $"Section {section}";

    private static string ArticlePath(int section, int article) => $"/section-{section}/article-{article}";

    private TestSite Build()
    {
        var specialLinks = AddFilesAndRedirects();
        AddHomePage();
        AddStaticPages();

        for (var section = 0; section < SectionCount; section++)
            AddSection(section);

        for (var index = 0; index < ArticleCount; index++)
            AddArticle(index, specialLinks);

        var pageCount = Responses.Values.Count(response => response.ContentType == HtmlContentType);

        return new TestSite(Responses, pageCount + FileCount + BrokenLinkCount);
    }

    /// <summary>
    /// Adds the files and the redirects.
    /// </summary>
    /// <returns>The links to the files, the redirects and the broken links; each is placed on one article.</returns>
    private List<string> AddFilesAndRedirects()
    {
        var links = new List<string>();

        for (var index = 0; index < FileCount; index++)
        {
            var path = $"/files/report-{index}.pdf";
            var body = new byte[FileSize];
            Random.NextBytes(body);
            Responses[path] = new TestSiteResponse(FileContentType, body, null);
            links.Add(path);
        }

        for (var index = 0; index < RedirectCount; index++)
        {
            var path = $"/old/{index}";
            Responses[path] = new TestSiteResponse(null, [], RandomArticlePath());
            links.Add(path);
        }

        for (var index = 0; index < BrokenLinkCount; index++)
            links.Add($"/broken/{index}");

        return links;
    }

    private void AddHomePage()
    {
        var main = new StringBuilder("<h1>Home</h1>\n<ul class=\"sections\">\n");

        for (var section = 0; section < SectionCount; section++)
            main.Append("<li>").Append(Anchor(SectionPath(section), SectionTitle(section))).Append("</li>\n");

        main.Append("</ul>\n<ul class=\"latest\">\n");

        for (var index = 0; index < LatestArticlesOnHomePage; index++)
            main.Append("<li>").Append(Anchor(RandomArticlePath(), Text(6))).Append("</li>\n");

        main.Append("</ul>\n");
        AddPage("/", CreatePage("Home", Anchor("/", "Home"), main.ToString(), PageSize));
    }

    private void AddStaticPages()
    {
        foreach (var name in StaticPageNames)
            AddPage($"/{name}", CreatePage(name, Anchor("/", "Home"), $"<h1>{name}</h1>\n", PageSize));
    }

    /// <summary>
    /// Adds a section page and its listing pages; together the listing pages link to every article of the section.
    /// </summary>
    /// <param name="section">The section number.</param>
    private void AddSection(int section)
    {
        var pagination = new StringBuilder("<nav class=\"pagination\">\n");

        for (var page = 1; page <= ListingPagesPerSection; page++)
            pagination.Append(Anchor($"{SectionPath(section)}?page={page}&amp;sort=date", $"Page {page}"));

        pagination.Append("</nav>\n");

        var breadcrumbs = Anchor("/", "Home") + Anchor(SectionPath(section), SectionTitle(section));
        AddPage(SectionPath(section), CreatePage(SectionTitle(section), breadcrumbs, $"<h1>{SectionTitle(section)}</h1>\n{pagination}", PageSize));

        for (var page = 1; page <= ListingPagesPerSection; page++)
        {
            var main = new StringBuilder($"<h1>{SectionTitle(section)}, page {page}</h1>\n<ul class=\"articles\">\n");
            var firstArticle = (page - 1) * ArticlesPerListingPage;

            for (var article = firstArticle; article < firstArticle + ArticlesPerListingPage; article++)
                main.Append("<li>").Append(Anchor(ArticlePath(section, article), Text(6))).Append("<p>").Append(Text(40)).Append("</p></li>\n");

            main.Append("</ul>\n").Append(pagination);
            AddPage($"{SectionPath(section)}?page={page}&sort=date", CreatePage(SectionTitle(section), breadcrumbs, main.ToString(), PageSize));
        }
    }

    /// <summary>
    /// Adds an article with links in the text, an optional link to a file, a redirect or a broken link, related articles and external links.
    /// </summary>
    /// <param name="index">The article number across all sections.</param>
    /// <param name="specialLinks">The links to files, redirects and broken links, spread evenly over the articles.</param>
    private void AddArticle(int index, List<string> specialLinks)
    {
        var section = index / ArticlesPerSection;
        var article = index % ArticlesPerSection;
        var main = new StringBuilder($"<article>\n<h1>{Text(6)}</h1>\n");
        var bodyLinkCount = Random.Next(MinBodyLinksPerArticle, MaxBodyLinksPerArticle + 1);

        for (var link = 0; link < bodyLinkCount; link++)
            main.Append("<p>").Append(Text(40)).Append(' ').Append(Anchor(BodyLinkHref(section), Text(3))).Append(' ').Append(Text(20)).Append("</p>\n");

        var specialLinkInterval = ArticleCount / specialLinks.Count;

        if (index % specialLinkInterval == 0 && index / specialLinkInterval < specialLinks.Count)
            main.Append("<p>").Append(Anchor(specialLinks[index / specialLinkInterval], "Download")).Append("</p>\n");

        main.Append($"<img src=\"/images/{index}.png\" alt=\"{Text(3)}\">\n<section class=\"related\">\n<h2>Related</h2>\n");

        for (var link = 0; link < RelatedLinksPerArticle; link++)
            main.Append(Anchor(RandomArticlePath(), Text(4)));

        main.Append("</section>\n");

        for (var link = 0; link < ExternalLinksPerArticle; link++)
            main.Append(Anchor($"https://example.org/{RandomWord()}", "External"));

        main.Append("</article>\n");

        var breadcrumbs = Anchor("/", "Home") + Anchor(SectionPath(section), SectionTitle(section)) + Anchor(ArticlePath(section, article), "Article");
        var size = Random.Next(MinArticleSize, MaxArticleSize + 1);
        AddPage(ArticlePath(section, article), CreatePage("Article", breadcrumbs, main.ToString(), size));
    }

    /// <summary>
    /// Creates a link to a random article in one of the forms found on real sites.
    /// </summary>
    /// <param name="fromSection">The section of the page the link is placed on.</param>
    /// <returns>A root-relative, absolute or relative link, or a root-relative link with a fragment.</returns>
    private string BodyLinkHref(int fromSection)
    {
        var section = Random.Next(SectionCount);
        var article = Random.Next(ArticlesPerSection);

        return Random.Next(4) switch
        {
            0 => ArticlePath(section, article),
            1 => Origin + ArticlePath(section, article),
            2 => section == fromSection ? $"article-{article}" : $"../section-{section}/article-{article}",
            _ => $"{ArticlePath(section, article)}#comments",
        };
    }

    /// <summary>
    /// Creates an HTML page with the site's head, header menu, breadcrumbs and footer, filled with text up to the target size.
    /// </summary>
    /// <param name="title">The page title.</param>
    /// <param name="breadcrumbs">The breadcrumb links.</param>
    /// <param name="main">The main content.</param>
    /// <param name="targetSize">The approximate page size in characters.</param>
    /// <returns>The page HTML.</returns>
    private string CreatePage(string title, string breadcrumbs, string main, int targetSize)
    {
        var page = new StringBuilder(targetSize + FooterSize);
        page.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<title>").Append(title).Append("</title>\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<link rel=\"stylesheet\" href=\"/assets/site.css\">\n")
            .Append("<style>\n").Append(InlineStyle).Append("</style>\n")
            .Append("<script>\n").Append(InlineScript).Append("</script>\n")
            .Append("</head>\n<body>\n<header class=\"site-header\">\n<nav class=\"menu\">\n")
            .Append(Anchor("/", "Home"));

        for (var section = 0; section < SectionCount; section++)
            page.Append(Anchor(SectionPath(section), SectionTitle(section)));

        page.Append(Anchor("/contact", "Contact"))
            .Append("</nav>\n</header>\n<nav class=\"breadcrumbs\">\n").Append(breadcrumbs).Append("</nav>\n<main>\n")
            .Append(main);

        // Body text up to the target size, leaving room for the footer.
        while (page.Length < targetSize - FooterSize)
            page.Append("<p>").Append(Text(60)).Append("</p>\n");

        page.Append("</main>\n<!-- footer -->\n<footer class=\"site-footer\">\n<nav>\n");

        foreach (var name in StaticPageNames)
            page.Append(Anchor($"/{name}", name));

        page.Append(Anchor("mailto:info@example.com", "Email"))
            .Append(Anchor("tel:+15550100", "Phone"))
            .Append(Anchor("javascript:void(0)", "Back to top"))
            .Append(Anchor("https://example.org/social", "Social"))
            .Append(Anchor("https://example.com/partner", "Partner"))
            .Append("</nav>\n</footer>\n</body>\n</html>\n");

        return page.ToString();
    }

    private string CreateInlineStyle()
    {
        var style = new StringBuilder();

        for (var index = 0; index < 60; index++)
            style.Append($".c{index} {{ margin: {Random.Next(20)}px; padding: {Random.Next(20)}px; color: #{Random.Next(0x1000000):x6}; }}\n");

        return style.ToString();
    }

    private string CreateInlineScript()
    {
        var script = new StringBuilder();

        for (var index = 0; index < 80; index++)
            script.Append($"function f{index}(a, b) {{ return a * {Random.Next(100)} + b > {Random.Next(1000)} ? 'x{index}' : 'y{index}'; }}\n");

        return script.ToString();
    }

    private void AddPage(string path, string html) =>
        Responses[path] = new TestSiteResponse(HtmlContentType, Encoding.UTF8.GetBytes(html), null);

    private string RandomArticlePath() => ArticlePath(Random.Next(SectionCount), Random.Next(ArticlesPerSection));

    private string RandomWord() => Words[Random.Next(Words.Length)];

    private string Text(int wordCount)
    {
        var text = new StringBuilder(RandomWord());

        for (var index = 1; index < wordCount; index++)
            text.Append(' ').Append(RandomWord());

        return text.ToString();
    }
}
