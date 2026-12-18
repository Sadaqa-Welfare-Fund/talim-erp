using System.Linq;
using System.Text.RegularExpressions;
using Ardalis.Result;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Application.Contracts.Services;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Infrastructure.Options;
using Talim.Erp.Notifications.Infrastructure.Services.Email;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Talim.Erp.Notifications.Infrastructure.Services;

/// <summary>
/// Builds rendered notification content from stored templates and metadata.
/// HTML-encodes token values in HTML templates to prevent XSS.
/// Wraps plain-text emails in a branded HTML layout when no template is specified.
/// </summary>
public sealed class NotificationContentBuilder(
    INotificationTemplateRepository templateRepository,
    ILogger<NotificationContentBuilder> logger,
    IOptions<PortalOptions> portalOptions) : INotificationContentBuilder
{
    private static readonly Regex TokenRegex = new(@"{{(?<key>[^}]+)}}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // Line-break characters that must not survive in an email subject (header-injection vectors):
    // CR, LF, NEL (0x85), and the Unicode line/paragraph separators (0x2028/0x2029).
    private static readonly char[] LineBreakChars = ['\r', '\n', (char)0x0085, (char)0x2028, (char)0x2029];

    private readonly INotificationTemplateRepository _templateRepository = templateRepository;
    private readonly ILogger<NotificationContentBuilder> _logger = logger;
    private readonly string _portalBaseUrl = portalOptions.Value.BaseUrl.TrimEnd('/');

    /// <inheritdoc />
    public async Task<Result<NotificationContent>> BuildAsync(Notification notification, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(notification.TemplateKey))
        {
            var body = WrapInBrandedLayout(notification.Body, notification.GetMetadata());
            return Result.Success(new NotificationContent(SanitizeSubject(notification.Subject), body, true));
        }

        var template = await _templateRepository.GetByKeyAsync(notification.TemplateKey, cancellationToken);

        if (template is null)
        {
            _logger.LogWarning("Notification template '{TemplateKey}' not found; falling back to stored content.", notification.TemplateKey);
            // The template row is missing, so treat the stored body exactly like the no-template path: wrap it
            // in the branded HTML layout, which HTML-encodes the body. Returning notification.Body verbatim with
            // isHtml=true (as this branch previously did) shipped un-encoded stored content into an HTML email —
            // an injection/XSS vector inconsistent with the encoded no-template and template-found branches.
            var fallbackBody = WrapInBrandedLayout(notification.Body, notification.GetMetadata());
            return Result.Success(new NotificationContent(SanitizeSubject(notification.Subject), fallbackBody, true));
        }

        var metadata = WithBuiltInTokens(notification.GetMetadata());

        var subject = ReplaceTokens(template.SubjectTemplate, metadata, htmlEncode: false);
        var body2 = ReplaceTokens(template.BodyTemplate, metadata, htmlEncode: template.IsHtml);

        return Result.Success(new NotificationContent(SanitizeSubject(subject), body2, template.IsHtml));
    }

    /// <summary>
    /// Replaces every line-break character with a space to prevent email-header injection (some senders
    /// pass the subject through verbatim). Covers CR, LF, NEL (0x85), and the Unicode line/paragraph
    /// separators (0x2028/0x2029) — not just ASCII CRLF — then trims the result.
    /// </summary>
    private static string SanitizeSubject(string subject)
    {
        if (string.IsNullOrEmpty(subject))
        {
            return subject;
        }

        var cleaned = new string(subject.Select(c => LineBreakChars.Contains(c) ? ' ' : c).ToArray());
        return cleaned.Trim();
    }

    /// <summary>Only http/https URLs are safe to render as a clickable link (blocks <c>javascript:</c> etc.).</summary>
    private static bool IsHttpUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>
    /// Copies the notification's metadata and stamps the built-in tokens on top. <c>PortalUrl</c> is the
    /// SYSTEM's value — the configured portal origin, trailing slash trimmed — and deliberately overwrites
    /// any caller-supplied entry, so templates can compose absolute CTAs as
    /// <c>{{PortalUrl}}{{ActionUrl}}</c> without a producer ever being able to point them elsewhere.
    /// </summary>
    private IReadOnlyDictionary<string, string> WithBuiltInTokens(IReadOnlyDictionary<string, string> metadata)
    {
        var tokens = new Dictionary<string, string>(metadata)
        {
            ["PortalUrl"] = _portalBaseUrl,
        };
        return tokens;
    }

    private static string ReplaceTokens(string template, IReadOnlyDictionary<string, string> metadata, bool htmlEncode)
    {
        return TokenRegex.Replace(template, match =>
        {
            var key = match.Groups["key"].Value;
            if (!metadata.TryGetValue(key, out var value)) return match.Value;
            return htmlEncode ? System.Net.WebUtility.HtmlEncode(value) : value;
        });
    }

    private static string WrapInBrandedLayout(string body, IReadOnlyDictionary<string, string> metadata)
    {
        var firstName = metadata.TryGetValue("FirstName", out var fn)
            ? System.Net.WebUtility.HtmlEncode(fn)
            : null;
        var actionUrl = metadata.TryGetValue("ActionUrl", out var url) && IsHttpUrl(url) ? url : null;
        var encodedBody = System.Net.WebUtility.HtmlEncode(body);

        var contentHtml = "<div style=\"font-size:15px;line-height:1.6;color:#374151;\">";
        if (!string.IsNullOrWhiteSpace(firstName))
        {
            contentHtml += $"<p style=\"margin:0 0 16px;\">Hi {firstName},</p>";
        }
        contentHtml += $"<p style=\"margin:0 0 16px;\">{encodedBody}</p>";
        if (!string.IsNullOrWhiteSpace(actionUrl))
        {
            contentHtml += $"<p style=\"margin:24px 0 0;\"><a href=\"{System.Net.WebUtility.HtmlEncode(actionUrl)}\" style=\"display:inline-block;padding:10px 24px;background-color:#2563eb;color:#ffffff;text-decoration:none;border-radius:6px;font-weight:600;\">View</a></p>";
        }
        contentHtml += "</div>";

        try
        {
            var layout = EmailTemplateLoader.LoadRawTemplate("_Layout");
            return layout.Replace("{{content}}", contentHtml);
        }
        catch
        {
            return contentHtml;
        }
    }
}
