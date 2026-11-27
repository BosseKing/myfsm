using FsmHub.Modules.Traffic.Domain;

namespace FsmHub.Modules.Traffic.Application;

/// <summary>Moteur de recherche reconnu : nom affiché, marqueurs du User-Agent, domaines de vérification DNS.</summary>
public sealed record SearchEngine(string Name, string[] Markers, string[] Domains);

/// <summary>Résultat du classement d'un User-Agent.</summary>
public sealed record ClientIdentity(ClientKind Kind, string? Name, SearchEngine? Engine = null);

/// <summary>
/// Classe une requête d'après son User-Agent. Les robots honnêtes se déclarent : on les reconnaît et on les bloque
/// (IA, aspirateurs). Un robot qui se fait passer pour un navigateur est arrêté par les limites de débit.
/// </summary>
public static class BotClassifier
{
    /// <summary>Robots d'IA (entraînement, assistants, recherche par IA) : toujours bloqués.</summary>
    public static readonly string[] AiBots =
    [
        "GPTBot", "ChatGPT-User", "OAI-SearchBot", "ClaudeBot", "Claude-User", "Claude-SearchBot", "Claude-Web", "anthropic-ai",
        "CCBot", "PerplexityBot", "Perplexity-User", "Bytespider", "Amazonbot", "Applebot-Extended", "GoogleOther", "Google-CloudVertexBot",
        "Google-Extended", "Gemini-Deep-Research", "cohere-ai", "cohere-training-data-crawler", "Diffbot", "FacebookBot", "meta-externalagent",
        "meta-externalfetcher", "ImagesiftBot", "Omgilibot", "omgili", "YouBot", "Timpibot", "AI2Bot", "Ai2Bot-Dolma", "PanguBot", "DuckAssistBot",
        "MistralAI-User", "iaskspider", "Webzio-Extended", "VelenPublicWebCrawler", "Novellum", "img2dataset", "Brightbot", "TikTokSpider",
        "ICC-Crawler", "Crawlspace", "FirecrawlAgent", "LinerBot", "Manus-User", "QuillBot", "Kangaroo Bot", "Cotoyogi", "bigsur.ai",
        "Andibot", "Echobot", "Factset_spyderbot", "Sidetrade", "PetalBot", "SemrushBot-OCOB", "Scrapy",
    ];

    /// <summary>Moteurs de recherche connus (seuls ceux de Traffic:AllowedSearchEngines passent, après vérification DNS).</summary>
    public static readonly SearchEngine[] SearchEngines =
    [
        new("Google", ["Googlebot", "Google-InspectionTool", "Storebot-Google", "AdsBot-Google"], ["googlebot.com", "google.com"]),
        new("Bing", ["bingbot", "BingPreview", "msnbot"], ["search.msn.com"]),
        new("Apple", ["Applebot"], ["applebot.apple.com"]),
        new("DuckDuckGo", ["DuckDuckBot"], []),
        new("Yandex", ["YandexBot", "YandexImages"], ["yandex.ru", "yandex.net", "yandex.com"]),
        new("Baidu", ["Baiduspider"], ["baidu.com", "baidu.jp"]),
        new("Yahoo", ["Slurp"], ["crawl.yahoo.net"]),
    ];

    /// <summary>Outils HTTP, bibliothèques et navigateurs automatisés : aspiration.</summary>
    private static readonly string[] Tools =
    [
        "curl/", "Wget/", "python-requests", "python-urllib", "Python/", "aiohttp", "httpx", "Go-http-client", "okhttp", "Java/", "Apache-HttpClient",
        "libwww-perl", "node-fetch", "axios/", "undici", "got (", "PostmanRuntime", "insomnia", "HTTPie", "GuzzleHttp", "Ruby", "Faraday",
        "HeadlessChrome", "PhantomJS", "Puppeteer", "Playwright", "Selenium", "wkhtmltopdf", "masscan", "zgrab", "Nmap", "Nikto", "sqlmap",
        "nuclei", "HttpClient", "WinHttp", "Scraper", "colly", "Mechanize",
    ];

    /// <summary>Mots qui trahissent un robot qui se déclare.</summary>
    private static readonly string[] BotWords = ["bot", "crawler", "spider", "crawl", "scrape", "fetcher", "archiver", "monitor", "checker", "preview"];

    public static ClientIdentity Classify(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent)) return new(ClientKind.Vide, null);
        var ua = userAgent.Trim();

        // Application mobile myFsm (en-tête dédié ; client HTTP Dart des versions précédentes).
        if (Contains(ua, "myFsm-mobile/") || ua.StartsWith("Dart/", StringComparison.OrdinalIgnoreCase)) return new(ClientKind.Application, "myFsm (appli)");

        if (FirstMatch(ua, AiBots) is { } ai) return new(ClientKind.RobotIa, ai);

        foreach (var engine in SearchEngines)
        {
            if (FirstMatch(ua, engine.Markers) is not null) return new(ClientKind.MoteurRecherche, engine.Name, engine);
        }

        if (FirstMatch(ua, Tools) is { } tool) return new(ClientKind.Aspirateur, tool.TrimEnd('/', ' ', '('));
        if (FirstMatch(ua, BotWords) is not null) return new(ClientKind.Robot, Shorten(ua));

        // Tous les navigateurs actuels s'annoncent « Mozilla/5.0 ». Un autre client non déclaré est traité comme un robot.
        return ua.StartsWith("Mozilla/", StringComparison.OrdinalIgnoreCase) ? new(ClientKind.Navigateur, null) : new(ClientKind.Robot, Shorten(ua));
    }

    private static string? FirstMatch(string ua, string[] markers) => markers.FirstOrDefault(m => Contains(ua, m));

    private static bool Contains(string ua, string marker) => ua.Contains(marker, StringComparison.OrdinalIgnoreCase);

    private static string Shorten(string ua) => ua.Length <= 60 ? ua : ua[..60];
}
